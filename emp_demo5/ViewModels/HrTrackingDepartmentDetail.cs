using System.Collections.Generic;

namespace emp_demo5.ViewModels
{
    // Represents a single employee's score details for the tables
    public class EmployeeScoreInfo
    {
        public int HrCode { get; set; }
        public string FullName { get; set; }
        public string Unit { get; set; } 

        public int KpiScore { get; set; }
        public int CompetencyScore { get; set; }
        public int AdherenceScore { get; set; }
        public int TotalScore { get; set; }
        public bool IsRecommendedForPromotion { get; set; }
        public string NextPromotion { get; set; }


    }

    // Represents a single unit within the department
    public class UnitViewModel
    {
        public string UnitName { get; set; }
        public List<EmployeeScoreInfo> Employees { get; set; } = new List<EmployeeScoreInfo>();
    }

    // Main ViewModel for the Department Detail page
    public class HrTrackingDepartmentDetail
    {
        public string DepartmentName { get; set; }
        public int NotSubmittedCount { get; set; }
        public int SubmittedNotConfirmedCount { get; set; }
        public int SubmittedConfirmedCount { get; set; }
        public double AverageScore { get; set; }
        public int PendingAppraisalsCount { get; set; }


        public int PendingPromotionCount { get; set; }
        public int PendingSalaryAdjustmentCount { get; set; }
        public int RecommendedForPromotionCount { get; set; } // For "Approved Promotions"
        public int SalaryAdjustmentRequestedCount { get; set; } // For "Approved Salary Adjustments"
        public int RejectedPromotionCount { get; set; }
        public int RejectedSalaryAdjustmentCount { get; set; }


        // NEW PROPERTIES
        public List<EmployeeScoreInfo> TopEmployeesByUnit { get; set; } = new List<EmployeeScoreInfo>();
        public List<UnitViewModel> Units { get; set; } = new List<UnitViewModel>();
        public CompanyScoreAverages DepartmentAverages { get; set; }
        public CompanyScoreAverages CompanyAverages { get; set; }

    }
}
