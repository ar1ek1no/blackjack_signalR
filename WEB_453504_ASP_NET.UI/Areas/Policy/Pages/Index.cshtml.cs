using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc.RazorPages;

namespace WEB_453504_ASP_NET.UI.Areas_Policy_Pages;

// страница политики доступна без входа, хотя остальные Razor Pages требуют роль admin
[AllowAnonymous]
public class IndexModel : PageModel
{
    public void OnGet()
    {
    }
}
