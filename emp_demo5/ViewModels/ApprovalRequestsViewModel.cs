// Add to ViewModels folder
using emp_demo5.Models;

namespace emp_demo5.ViewModels
{
    public class ApprovalRequestsViewModel
    {
        public bool IsUserAdmin { get; set; }
        public bool IsDepartmentManager { get; set; }
        public bool IsTopLevelManager { get; set; }
        public List<ApprovalRequestInfo> PendingApprovals { get; set; } = new List<ApprovalRequestInfo>();
    }

    public class ApprovalRequestInfo
    {
        public Guid SubmissionIdentifier { get; set; }
        public int EmployeeHrCode { get; set; }
        public string EmployeeFullName { get; set; } = string.Empty;
        public string Department { get; set; } = string.Empty;
        public string Unit { get; set; } = string.Empty;
        public string Title { get; set; } = string.Empty;
        public string Level { get; set; } = string.Empty;
        public int CompetencyScore { get; set; }
        public int KpiScore { get; set; }
        public int AdherenceScore { get; set; }
        public int TotalScore { get; set; }
        public string EvaluatorName { get; set; } = string.Empty;
        public DateTime EvaluationDate { get; set; }
        public bool IsSelected { get; set; }

        /// <summary>
        /// Flag for promotion recommendation (0 = No, 1 = Yes).
        /// </summary>
        public int RecommendToPromote { get; set; }

        /// <summary>
        /// The recommended salary adjustment option.
        /// </summary>
        public SalaryAdjustmentOption SalaryAdjustment { get; set; }
        // --- END OF NEW PROPERTIES ---
    }
}