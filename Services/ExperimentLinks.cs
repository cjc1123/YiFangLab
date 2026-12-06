using Microsoft.AspNetCore.Mvc;
using YiFangLab.Models;

namespace YiFangLab.Services
{
    /// <summary>把实验类型映射到当前已开放的实验页面，供列表和导航复用。</summary>
    public static class ExperimentLinks
    {
        public static string Resolve(IUrlHelper url, ExperimentType type) => type switch
        {
            ExperimentType.LinearFit => url.Action("Index", "LinearFit") ?? "/LinearFit",
            ExperimentType.TrainTestSplit => url.Action("Index", "TrainTest") ?? "/TrainTest",
            ExperimentType.DecisionTreeSingleFeature => url.Action("Index", "DecisionTree") ?? "/DecisionTree",
            ExperimentType.DecisionTreeTwoFeatures => url.Action("Index", "TreeDepth") ?? "/TreeDepth",
            _ => url.Action("Index", "Lab") ?? "/Lab"
        };
    }
}