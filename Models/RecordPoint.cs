namespace YiFangLab.Models;

public class RecordPoint
{
    public long Id { get; set; }

    public int RecordId { get; set; }

    public int Sequence { get; set; }

    public double X { get; set; }

    public double Y { get; set; }

    public SampleSplit? Split { get; set; }
}