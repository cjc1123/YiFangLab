using System.Text.Json;
using Microsoft.AspNetCore.Mvc;
using YiFangLab.Models;

namespace YiFangLab.Controllers
{
    public class LabController(IWebHostEnvironment environment) : Controller
    {
        [HttpGet]
        public IActionResult Index()
        {
            return View();
        }

        [HttpGet]
        public async Task<IActionResult> LinearFit(CancellationToken cancellationToken)
        {
            var file = environment.ContentRootFileProvider.GetFileInfo("Data/Labs/linear-fit-pharmacopoeia-2020.json");
            await using var stream = file.CreateReadStream();
            var dataset = await JsonSerializer.DeserializeAsync<LinearFitDataset>(
                stream, JsonSerializerOptions.Web, cancellationToken);

            if (dataset?.Samples is not { Length: >= 2 })
            {
                throw new InvalidDataException("The linear fit dataset must contain at least two samples.");
            }

            return View(dataset);
        }

        [HttpGet]
        public async Task<IActionResult> TrainTest(CancellationToken cancellationToken)
        {
            var file = environment.ContentRootFileProvider.GetFileInfo("Data/Labs/linear-fit-pharmacopoeia-2020.json");
            await using var stream = file.CreateReadStream();
            var dataset = await JsonSerializer.DeserializeAsync<LinearFitDataset>(
                stream, JsonSerializerOptions.Web, cancellationToken);

            return View(TrainTestSplit.FromDataset(dataset!));
        }

        [HttpGet]
        public IActionResult Records()
        {
            return View();
        }
    }
}
