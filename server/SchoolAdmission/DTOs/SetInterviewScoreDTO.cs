namespace SchoolAdmission.DTOs;

/// <summary>
/// Request body for setting an interview score.
/// </summary>
public class SetInterviewScoreDTO
{
    /// <summary>
    /// The interview score value (0–40).
    /// </summary>
    public double Score { get; set; }

    /// <summary>
    /// The interview lab number the student was interviewed in (1–<see cref="Models.InterviewLabConstants.TotalInterviewLabs"/>).
    /// Defaults to 1 if not supplied.
    /// </summary>
    public int InterviewLab { get; set; } = 1;

    /// <summary>
    /// Presentation Skills rating (0–10).
    /// </summary>
    public double? PresentationSkills { get; set; }

    /// <summary>
    /// Technical & Software Skills rating (0–10).
    /// </summary>
    public double? TechnicalSoftwareSkills { get; set; }

    /// <summary>
    /// Problem-Solving & Logical Thinking rating (0–10).
    /// </summary>
    public double? ProblemSolvingLogicalThinking { get; set; }

    /// <summary>
    /// Communication & Teamwork rating (0–10).
    /// </summary>
    public double? CommunicationTeamwork { get; set; }
}
