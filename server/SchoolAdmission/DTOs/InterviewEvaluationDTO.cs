namespace SchoolAdmission.DTOs;

/// <summary>
/// Detailed evaluation ratings for an interview session stored inside AdmissionProfile.Metadata.
/// </summary>
public class InterviewEvaluationDTO
{
    public long InterviewScoreId { get; set; }
    public long InterviewerId { get; set; }
    public int InterviewLab { get; set; } = 1;
    public double PresentationSkills { get; set; }
    public double TechnicalSoftwareSkills { get; set; }
    public double ProblemSolvingLogicalThinking { get; set; }
    public double CommunicationTeamwork { get; set; }
}
