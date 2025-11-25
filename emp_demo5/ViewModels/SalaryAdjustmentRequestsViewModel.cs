// SalaryAdjustmentRequestsViewModel.cs
using emp_demo5.Models;
using System.Collections.Generic; // Add any other using statements you need

namespace emp_demo5.ViewModels // <-- THIS WAS THE MISSING PIECE
{
    public class SalaryAdjustmentRequestsViewModel
    {
        public List<SalaryAdjustmentRequestInfo> SalaryAdjustmentRequests { get; set; } = new List<SalaryAdjustmentRequestInfo>();
    }

    public class SalaryAdjustmentRequestInfo
    {
        public Guid SubmissionIdentifier { get; set; }
        public int EmployeeHrCode { get; set; }
        public string EmployeeFullName { get; set; } = string.Empty;
        public string Department { get; set; } = string.Empty;
        public string Unit { get; set; } = string.Empty;
        public string Title { get; set; } = string.Empty;
        public string CurrentLevel { get; set; } = string.Empty;
        public SalaryAdjustmentOption RequestedAdjustment { get; set; }
        public string? AdjustmentJustification { get; set; }

        public int? SalaryAdjustementRecommendByHrCode { get; set; }
        public string? SalaryAdjustementRecommendByName { get; set; }
        public DateTime? SalaryAdjustementRecommendedDate { get; set; }
        public string EvaluatorName { get; set; } = string.Empty;
        public DateTime EvaluationDate { get; set; }
        public int CompetencyScore { get; set; }
        public int KpiScore { get; set; }
        public int AdherenceScore { get; set; }
        public int TotalScore { get; set; }
        public string FirstApproverName { get; set; }
        public DateTime? FirstApprovalDate { get; set; }

    }
}