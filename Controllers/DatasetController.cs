using Microsoft.AspNetCore.Mvc;

namespace YiFangLab.Controllers
{
    public class DatasetController : Controller
    {
        [HttpGet]
        public IActionResult Index()
        {
            return View();
        }
    }
}
