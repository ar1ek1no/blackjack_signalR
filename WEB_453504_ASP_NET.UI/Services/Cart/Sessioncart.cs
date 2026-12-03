using System.Security.Claims;
using WEB_453504_ASP_NET.Domain.Entities;
using WEB_453504_ASP_NET.UI.Extensions;

namespace WEB_453504_ASP_NET.UI.Services.Cart;

public class SessionCart : Domain.Entities.Cart
{
    private readonly IHttpContextAccessor _httpContextAccessor;
    private readonly ILogger<SessionCart> _logger;

    public SessionCart(IHttpContextAccessor httpContextAccessor, ILogger<SessionCart> logger)
    {
        _httpContextAccessor = httpContextAccessor;
        _logger = logger;

        var context = _httpContextAccessor.HttpContext;
        var userId = context?.User.Claims.FirstOrDefault(c => c.Type == ClaimTypes.NameIdentifier)?.Value;

        // корзина из сессии кладётся в базовый словарь, иначе Count и TotalPrice считают по пустому
        var stored = context?.Session.Get<Domain.Entities.Cart>($"cart_{userId}");
        if (stored != null)
        {
            CartItems = stored.CartItems;
        }
    }

    public override void AddToCart(MusicalInstrument instrument)
    {
        base.AddToCart(instrument);
        SaveCart();
    }

    public override void RemoveItems(int id)
    {
        base.RemoveItems(id);
        SaveCart();
    }

    public override void ClearAll()
    {
        base.ClearAll();
        SaveCart();
    }

    private void SaveCart()
    {
        var context = _httpContextAccessor.HttpContext;
        var userId = context?.User.Claims.FirstOrDefault(c => c.Type == ClaimTypes.NameIdentifier)?.Value;
        context?.Session.Set($"cart_{userId}", this);
        _logger.LogInformation("корзина сохранена в сессию");
    }
}
