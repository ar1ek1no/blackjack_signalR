using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using WEB_453504_ASP_NET.Domain.Entities;
using WEB_453504_ASP_NET.UI.Services.InstrumentService;
using System.Security.Claims;


namespace WEB_453504_ASP_NET.UI.Controllers
{
    [Authorize]
    public class CartController : Controller
    {
        Cart _cart;
        IInstrumentService _instrumentService;
        ILogger<CartController> _logger;
        public CartController(IInstrumentService instrumentService, ILogger<CartController> logger, Cart cart)
        {
            _instrumentService = instrumentService;
            _logger = logger;
            _cart = cart;
        }
        public IActionResult Index()
        {
            return View(_cart);
        }

        [Route("[controller]/add/{id:int}")]
        public async Task<ActionResult> Add(int id, string returnUrl)
        {
            var data = await _instrumentService.GetInstrumentByIdAsync(id);
            if (data.Successfull && data.Data != null)
            {
                _cart.AddToCart(data.Data);
                _logger.LogInformation($"Корзина обновлена. {_cart.Count} товаров на сумму {_cart.TotalPrice}");
            }
            return Redirect(returnUrl);
        }

        [HttpPost]
        [Route("[controller]/delete/{id:int}")]
        public ActionResult Delete(int id, string returnUrl)
        {
            _cart.RemoveItems(id);
            _logger.LogInformation($"Корзина обновлена. {_cart.Count} товаров на сумму {_cart.TotalPrice}");
            return Redirect(returnUrl);
        }
    }
}
