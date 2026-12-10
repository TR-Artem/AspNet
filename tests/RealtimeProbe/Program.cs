using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.RegularExpressions;
using Microsoft.AspNetCore.Http.Connections;
using Microsoft.AspNetCore.SignalR.Client;

var baseUrl = args.Length > 0 ? args[0] : "http://127.0.0.1:5080";
var slotId = args.Length > 1 ? int.Parse(args[1]) : 17;

var cookies = new CookieContainer();
var handler = new HttpClientHandler
{
    CookieContainer = cookies,
    UseCookies = true,
    AllowAutoRedirect = true
};
using var http = new HttpClient(handler) { BaseAddress = new Uri(baseUrl) };

// 1. Cookie-вход пациента (хаб использует cookie-схему Identity)
var loginPage = await http.GetStringAsync("/Account/Login");
var requestToken = Regex.Match(
        loginPage, "name=\"__RequestVerificationToken\"[^>]*value=\"([^\"]+)\"")
    .Groups[1].Value;

var loginForm = new FormUrlEncodedContent(new Dictionary<string, string>
{
    ["Input.Email"] = "patient@medcenter.local",
    ["Input.Password"] = "Patient123!",
    ["__RequestVerificationToken"] = requestToken
});

var loginResponse = await http.PostAsync("/Account/Login", loginForm);
Console.WriteLine($"login: {(int)loginResponse.StatusCode} {loginResponse.RequestMessage?.RequestUri}");

// 1b. Cookie-вход второго врача — он не должен получать чужое событие
var doctorCookies = new CookieContainer();
var doctorHandler = new HttpClientHandler
{
    CookieContainer = doctorCookies,
    UseCookies = true,
    AllowAutoRedirect = true
};
using var doctorHttp = new HttpClient(doctorHandler) { BaseAddress = new Uri(baseUrl) };
var doctorLoginPage = await doctorHttp.GetStringAsync("/Account/Login");
var doctorToken = Regex.Match(
        doctorLoginPage, "name=\"__RequestVerificationToken\"[^>]*value=\"([^\"]+)\"")
    .Groups[1].Value;

var doctorLoginResponse = await doctorHttp.PostAsync("/Account/Login",
    new FormUrlEncodedContent(new Dictionary<string, string>
    {
        ["Input.Email"] = "doctor2@medcenter.local",
        ["Input.Password"] = "Doctor123!",
        ["__RequestVerificationToken"] = doctorToken
    }));
Console.WriteLine($"doctor2 login: {(int)doctorLoginResponse.StatusCode}");

// 2. JWT для API
async Task<string> ApiLoginAsync(string email, string password)
{
    using var client = new HttpClient { BaseAddress = new Uri(baseUrl) };
    var response = await client.PostAsJsonAsync("/api/auth/login", new { email, password });
    response.EnsureSuccessStatusCode();
    var payload = await response.Content.ReadFromJsonAsync<JsonElement>();
    return payload.GetProperty("token").GetString()!;
}

var patientToken = await ApiLoginAsync("patient@medcenter.local", "Patient123!");
var adminToken = await ApiLoginAsync("admin@medcenter.local", "Admin123!");

// 3. Подключение к хабу с cookie
var received = new TaskCompletionSource<string>(TaskCreationOptions.RunContinuationsAsynchronously);

var connection = new HubConnectionBuilder()
    .WithUrl(baseUrl + "/hubs/notifications", options =>
    {
        options.Cookies = cookies;
        options.Transports = HttpTransportType.LongPolling;
    })
    .WithAutomaticReconnect()
    .Build();

connection.On<JsonElement>("AppointmentStatusChanged", payload =>
{
    received.TrySetResult(payload.ToString());
});

await connection.StartAsync();
Console.WriteLine($"hub connected: {connection.State}");

var doctorCreated = false;
var doctorConnection = new HubConnectionBuilder()
    .WithUrl(baseUrl + "/hubs/notifications", options =>
    {
        options.Cookies = doctorCookies;
        options.Transports = HttpTransportType.LongPolling;
    })
    .Build();

doctorConnection.On<JsonElement>("AppointmentCreated", _ => doctorCreated = true);
await doctorConnection.StartAsync();
Console.WriteLine($"doctor2 hub connected: {doctorConnection.State}");

// 4. Создаём запись от пациента через API (JWT)
using var patientApi = new HttpClient { BaseAddress = new Uri(baseUrl) };
patientApi.DefaultRequestHeaders.Authorization =
    new System.Net.Http.Headers.AuthenticationHeaderValue("Bearer", patientToken);

var createResponse = await patientApi.PostAsJsonAsync("/api/v1/appointments", new
{
    timeSlotId = slotId,
    complaint = "Realtime probe"
});

if (!createResponse.IsSuccessStatusCode)
{
    Console.WriteLine($"create failed: {(int)createResponse.StatusCode} {await createResponse.Content.ReadAsStringAsync()}");
    return 1;
}

var created = await createResponse.Content.ReadFromJsonAsync<JsonElement>();
var appointmentId = created.GetProperty("id").GetInt32();
Console.WriteLine($"appointment created: {appointmentId}");

// Событие создания не должно уйти второму врачу
await Task.Delay(TimeSpan.FromSeconds(2));
Console.WriteLine(doctorCreated
    ? "FAIL: второй врач получил чужое событие AppointmentCreated"
    : "PASS: второй врач не получил чужое событие");

// 5. Админ меняет статус — сервис отправляет событие через IHubContext
using var adminApi = new HttpClient { BaseAddress = new Uri(baseUrl) };
adminApi.DefaultRequestHeaders.Authorization =
    new System.Net.Http.Headers.AuthenticationHeaderValue("Bearer", adminToken);

var updateResponse = await adminApi.PutAsJsonAsync(
    $"/api/v1/appointments/{appointmentId}", new { status = "Confirmed" });
Console.WriteLine($"admin confirm: {(int)updateResponse.StatusCode}");

// 6. Ждём событие
var completed = await Task.WhenAny(received.Task, Task.Delay(TimeSpan.FromSeconds(8)));
if (completed == received.Task)
{
    Console.WriteLine($"PASS: AppointmentStatusChanged received: {received.Task.Result}");
    await connection.DisposeAsync();
    await doctorConnection.DisposeAsync();
    return doctorCreated ? 1 : 0;
}

Console.WriteLine("FAIL: событие не получено за 8 секунд");
await connection.DisposeAsync();
await doctorConnection.DisposeAsync();
return 1;
