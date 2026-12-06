namespace YiFangLab.Models;

public enum UserRole
{
    Student,
    Admin
}

public enum AccountStatus
{
    Active,
    Disabled
}

public enum DatasetCategory
{
    RealData,
    Teaching
}

public enum PublishStatus
{
    Draft,
    Published
}

public enum ExperimentType
{
    LinearFit,
    TrainTestSplit,
    DecisionTreeSingleFeature,
    DecisionTreeTwoFeatures
}

public enum RecordStatus
{
    InProgress,
    Completed
}

public enum SampleSplit
{
    Training,
    Testing
}

public enum NoteVisibility
{
    Public,
    Private
}

public enum ContentStatus
{
    Visible,
    Hidden
}

public enum ImportStatus
{
    Pending,
    Passed,
    Failed
}