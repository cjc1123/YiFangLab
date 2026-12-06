namespace YiFangLab.Models;

public sealed record DatasetStatistics(
    int RecordCount,
    double LowerMin,
    double LowerMean,
    double LowerMedian,
    double LowerMax,
    double UpperMin,
    double UpperMean,
    double UpperMedian,
    double UpperMax,
    double PearsonR,
    double RSquared,
    int DistinctCoordinates);

public sealed record DatasetExperimentLink(string Title, string Url);

public sealed record DatasetCard(
    int Id,
    string Name,
    string Version,
    DatasetCategory Category,
    string Description,
    int RecordCount,
    int FieldCount,
    int SourceCount,
    IReadOnlyList<DatasetExperimentLink> Experiments,
    DateTime CreatedAt);

public sealed record DatasetIndexViewModel(IReadOnlyList<DatasetCard> Datasets);

public sealed record DatasetField(string Name, string Type, string Meaning, string Example);

public sealed record DatasetSampleRow(string Name, double Lower, double Upper, string SourceUrl);

public sealed record DatasetSourceLink(string Name, string Url, string? Note);

public sealed record ScatterDot(double Cx, double Cy, double Radius, string Label);

public sealed record ScatterTick(double Position, string Label);

public sealed record DatasetScatter(
    double PlotLeft,
    double PlotTop,
    double PlotRight,
    double PlotBottom,
    IReadOnlyList<ScatterDot> Dots,
    IReadOnlyList<ScatterTick> XTicks,
    IReadOnlyList<ScatterTick> YTicks);

public sealed record DatasetDetailViewModel(
    Dataset Dataset,
    IReadOnlyList<DatasetSourceLink> Sources,
    IReadOnlyList<DatasetExperimentLink> Experiments,
    DatasetStatistics Statistics,
    IReadOnlyList<DatasetField> Fields,
    IReadOnlyList<DatasetSampleRow> Preview,
    DatasetScatter Scatter);

public sealed record DatasetDownloadItem(int Id, string Name, string Version, int RecordCount);

public sealed record DatasetDownloadViewModel(IReadOnlyList<DatasetDownloadItem> Datasets);