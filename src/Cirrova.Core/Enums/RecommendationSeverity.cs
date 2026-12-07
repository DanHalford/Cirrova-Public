namespace Cirrova.Core.Enums;

public enum RecommendationSeverity
{
    /// <summary>Critical-impact finding - immediate attention required.</summary>
    Critical,

    /// <summary>High-impact finding — should be reviewed as a priority.</summary>
    High,

    /// <summary>Medium-impact finding — should be reviewed soon.</summary>
    Medium,

    /// <summary>Low-impact or informational finding.</summary>
    Low,
}
