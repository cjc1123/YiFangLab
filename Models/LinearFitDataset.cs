namespace YiFangLab.Models;

public sealed record LinearFitDataset(string Scope, LinearFitSample[] Samples);

public sealed record LinearFitSample(int EntryId, string Name, double Lower, double Upper)
{
    public string SourceUrl => $"https://ydz.chp.org.cn/#/item?bookId=1&entryId={EntryId}";
}
