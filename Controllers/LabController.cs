using Microsoft.AspNetCore.Mvc;

namespace YiFangLab.Controllers
{
    public class LabController : Controller
    {
        [HttpGet]
        public IActionResult Index()
        {
            return View();
        }

        [HttpGet]
        public IActionResult LinearFit()
        {
            return View();
        }

        [HttpGet]
        public IActionResult Records()
        {
            return View();
        }
    }
}
