// ViewModels/PromotionRequestsViewModel.cs
using Microsoft.AspNetCore.Mvc.Rendering;

namespace emp_demo5.ViewModels
{
    public class PromotionRequestsViewModel
    {
        public bool IsUserAdmin { get; set; }
        public bool IsPromotionManager { get; set; }
        public List<PromotionRequestInfo> PromotionRequests { get; set; } = new List<PromotionRequestInfo>();
    }

    public class PromotionRequestInfo
    {
        public Guid SubmissionIdentifier { get; set; }
        public int EmployeeHrCode { get; set; }
        public string EmployeeFullName { get; set; } = string.Empty;
        public string Department { get; set; } = string.Empty;
        public string Unit { get; set; } = string.Empty;
        public string Title { get; set; } = string.Empty;
        public string CurrentLevel { get; set; } = string.Empty;
        public string ProposedLevel { get; set; } = string.Empty;
        public string PromotionJustification { get; set; } = string.Empty;

        public int? PromotionRecommendedByHrCode { get; set; }
        public string PromotionRecommendedByName { get; set; }
        public DateTime? PromotionRecommendedDate { get; set; }
        public string EvaluatorName { get; set; } = string.Empty;
        public int EvaluatorHrCode { get; set; }
        public DateTime EvaluationDate { get; set; }
        public int TotalScore { get; set; }
        public int CompetencyScore { get; set; }
        public int KpiScore { get; set; }
        public int AdherenceScore { get; set; }

        // For admin processing
        public int PromotionStatus { get; set; } // 0 = Pending, 1 = Approved, 2 = Rejected
        public string RejectionReason { get; set; } = string.Empty;

        public string FirstApproverName { get; set; }
        public DateTime? FirstApprovalDate { get; set; }
    }
}