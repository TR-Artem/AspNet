import re
import sys
import time
import urllib.error
import urllib.parse
import urllib.request
import http.cookiejar

BASE = sys.argv[1] if len(sys.argv) > 1 else "http://127.0.0.1:5080"


def login(email, password):
    jar = http.cookiejar.CookieJar()
    opener = urllib.request.build_opener(urllib.request.HTTPCookieProcessor(jar))
    html = opener.open(BASE + "/Account/Login").read().decode()
    token = re.search(r'name="__RequestVerificationToken"[^>]*value="([^"]+)"', html).group(1)
    data = urllib.parse.urlencode({
        "Input.Email": email,
        "Input.Password": password,
        "__RequestVerificationToken": token}).encode()
    opener.open(urllib.request.Request(
        BASE + "/Account/Login", data=data,
        headers={"Content-Type": "application/x-www-form-urlencoded"}))
    return opener


def code(opener, path):
    try:
        with opener.open(BASE + path) as response:
            return response.status
    except urllib.error.HTTPError as error:
        return error.code


admin = login("admin@medcenter.local", "Admin123!")
doctor = login("doctor@medcenter.local", "Doctor123!")
patient = login("patient@medcenter.local", "Patient123!")

checks = [
    ("admin dashboard", admin, "/Admin/Dashboard", 200),
    ("admin users", admin, "/Admin/Users", 200),
    ("admin schedule", admin, "/Admin/Schedule", 200),
    ("doctor dashboard", doctor, "/Doctor/Dashboard", 200),
    ("patient appointments", patient, "/MyAppointments", 200),
    ("patient profile", patient, "/Account/Profile", 200),
    ("doctor cannot admin", doctor, "/Admin/Dashboard", 403),
    ("patient cannot doctor", patient, "/Doctor/Dashboard", 403),
]

failed = 0
for name, opener, path, expected in checks:
    actual = code(opener, path)
    ok = actual == expected
    failed += 0 if ok else 1
    print(("PASS" if ok else "FAIL"), name, actual, "expected", expected)

# Регистрация нового пользователя
jar = http.cookiejar.CookieJar()
opener = urllib.request.build_opener(urllib.request.HTTPCookieProcessor(jar))
html = opener.open(BASE + "/Account/Register").read().decode()
token = re.search(r'name="__RequestVerificationToken"[^>]*value="([^"]+)"', html).group(1)
email = f"newpatient{int(time.time())}@medcenter.local"
data = urllib.parse.urlencode({
    "Input.FullName": "Новый Пациент",
    "Input.Email": email,
    "Input.Phone": "+7 900 000-00-00",
    "Input.Password": "NewPass123",
    "Input.ConfirmPassword": "NewPass123",
    "__RequestVerificationToken": token}).encode()
with opener.open(urllib.request.Request(
        BASE + "/Account/Register", data=data,
        headers={"Content-Type": "application/x-www-form-urlencoded"})) as response:
    body = response.read().decode()
    ok = response.status == 200 and "Мои записи" in body
    failed += 0 if ok else 1
    print(("PASS" if ok else "FAIL"), "register + auto-login + redirect home",
          response.status, response.geturl())

# Logout: GET не разлогинивает, POST разлогинивает
before = code(opener, "/MyAppointments")
code(opener, "/Account/Logout")
after_get = code(opener, "/MyAppointments")
print(("PASS" if before == 200 and after_get == 200 else "FAIL"),
      "GET logout does not sign out", before, after_get)
if before != 200 or after_get != 200:
    failed += 1

page = opener.open(BASE + "/MyAppointments").read().decode()
token = re.search(r'name="csrf-token" content="([^"]+)"', page).group(1)
request = urllib.request.Request(
    BASE + "/Account/Logout", data=b"",
    headers={"X-CSRF-TOKEN": token,
             "Content-Type": "application/x-www-form-urlencoded"},
    method="POST")
response = opener.open(request)
after = opener.open(BASE + "/MyAppointments")
final_url = after.geturl()
ok = "/Account/Login" in final_url
failed += 0 if ok else 1
print(("PASS" if ok else "FAIL"), "POST logout signs out", final_url)

print("FAILED:", failed)
sys.exit(1 if failed else 0)
