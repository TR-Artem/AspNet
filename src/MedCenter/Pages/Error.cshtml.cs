using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;

namespace MedCenter.Pages;

[ResponseCache(Duration = 0, Location = ResponseCacheLocation.None, NoStore = true)]
[IgnoreAntiforgeryToken]
public class ErrorModel : PageModel
{
    public int Code { get; private set; } = 500;
    public string Title { get; private set; } = "Ошибка";
    public string Message { get; private set; } = "Что-то пошло не так.";

    public IActionResult OnGet(int? code = null)
    {
        if (code is not null)
        {
            Code = code.Value;
        }

        Response.StatusCode = Code;

        (Title, Message) = Code switch
        {
            400 => ("Некорректный запрос", "Сервер не смог обработать запрос. Проверьте данные и попробуйте снова."),
            401 => ("Требуется вход", "Чтобы открыть эту страницу, войдите в систему."),
            403 => ("Доступ запрещён", "У вашей учётной записи нет прав на этот раздел."),
            404 => ("Страница не найдена", "Возможно, адрес устарел или страница удалена."),
            500 => ("Внутренняя ошибка", "Мы уже записали ошибку в лог. Попробуйте позже."),
            _ => (Title, Message)
        };

        return Page();
    }
}
