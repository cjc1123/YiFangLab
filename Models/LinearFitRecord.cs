namespace YiFangLab.Models;

public sealed record LinearFitParameters(double Slope, double Intercept);

public sealed record LinearFitResult(double MeanSquaredError, double RSquared);

public sealed record SaveRecordRequest(double Slope, double Intercept, int DurationSeconds);