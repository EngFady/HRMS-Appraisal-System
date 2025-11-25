// ManagersDashboardViewModel.cs
using emp_demo5.Models;
using Microsoft.AspNetCore.Mvc.Rendering;

namespace emp_demo5.ViewModels
{
    public class ManagersDashboardViewModel
    {
        // Dropdown properties
        public List<SelectListItem> AvailableDepartments { get; set; } = new List<SelectListItem>();

        public string CurrentDepartment { get; set; }

        public bool ShouldDisableDepartmentDropdown { get; set; } = false;

        public bool IsUserAdmin { get; set; }

        // Card data

        public int PendingAppraisalsCount { get; set; }
        public int PendingApprovalRequestsCount { get; set; }


        public int PendingPromotionsCount { get; set; }
        public int PendingSalaryAdjustmentsCount { get; set; }



        public int UnhandledEmployeesCount { get; set; } 


        public int DepartmentEmployeesCount { get; set; }
        public int SubmittedEmployeesCount { get; set; }
        //public int NotSubmittedEmployeesCount { get; set; }
        public int ConfirmedEmployeesCount { get; set; }
        public int NotConfirmedEmployeesCount { get; set; }


        // Charts
        public DonutChartViewModel SubmittedDonutChart { get; set; } = new DonutChartViewModel();
        public PieChartViewModel ConfirmedPieChart { get; set; } = new PieChartViewModel();
        public BarChartViewModel UnitBarChart { get; set; } = new BarChartViewModel();
        //public List<EmployeeScoreInfo> TopEmployees { get; set; } = new List<EmployeeScoreInfo>();
        public List<EmployeeScoreInfoManagerDashboard> TopEmployees { get; set; } = new List<EmployeeScoreInfoManagerDashboard>();

        // Tables
        public List<UnitTableInfo> UnitsTable { get; set; } = new List<UnitTableInfo>();
        public List<EmployeeTableInfo> EmployeesTable { get; set; } = new List<EmployeeTableInfo>();
        public List<PriorAppraisalTableInfo> PriorAppraisalsTable { get; set; } = new List<PriorAppraisalTableInfo>();
        public List<BioDataTableInfo> BioDataTable { get; set; } = new List<BioDataTableInfo>();
        public List<EmployeeScoreInfoManagerDashboard> UnitScoresTable { get; set; } = new List<EmployeeScoreInfoManagerDashboard>();

        //public List<PendingPromotionInfo> PendingPromotions { get; set; } = new List<PendingPromotionInfo>();
        //public List<PendingSalaryAdjustmentInfo> PendingSalaryAdjustments { get; set; } = new List<PendingSalaryAdjustmentInfo>();
    }

    public class DonutChartViewModel
    {
        public List<string> Labels { get; set; } = new List<string>();
        public List<int> Data { get; set; } = new List<int>();
    }

    public class PieChartViewModel
    {
        public List<string> Labels { get; set; } = new List<string>();
        public List<int> Data { get; set; } = new List<int>();
    }

    public class BarChartViewModel
    {
        public List<string> Labels { get; set; } = new List<string>();
        public List<int> Data { get; set; } = new List<int>();
    }

    public class EmployeeScoreInfoManagerDashboard
    {
        public int HrCode { get; set; }
        public string FullName { get; set; } = string.Empty;
        public string Unit { get; set; } = string.Empty;
        public int KpiScore { get; set; }
        public int CompetencyScore { get; set; }
        public int AdherenceScore { get; set; }
        public int TotalScore { get; set; }
        public bool IsRecommendedForPromotion { get; set; }
        public string NextPromotion { get; set; } = string.Empty;
    }

    public class UnitTableInfo
    {
        public string UnitName { get; set; } = string.Empty;
        public int EmployeeCount { get; set; }
        public double AverageScore { get; set; }
    }

    public class EmployeeTableInfo
    {
        public int HrCode { get; set; }
        public string FullName { get; set; } = string.Empty;
        public string Department { get; set; } = string.Empty;
        public string Unit { get; set; } = string.Empty;
        public string Title { get; set; } = string.Empty;
        public string Level { get; set; } = string.Empty;
        public string DirectManagerName { get; set; } = string.Empty;

        public int CompetencyScore { get; set; }
        public int KpiScore { get; set; }
        public int AdherenceScore { get; set; }
        public int TotalScore { get; set; }
    }

    public class PriorAppraisalTableInfo
    {
        public int HrCode { get; set; }
        public float? FirstYear { get; set; }
        public float? SecondYear { get; set; }
        public float? ThirdYear { get; set; }
        public float? FourthYear { get; set; }
        public float? FifthYear { get; set; }
    }

    public class BioDataTableInfo
    {
        public int HrCode { get; set; }
        public float WorkingFromHome { get; set; }
        public float WorkingFromOffice { get; set; }
        public float SickLeave { get; set; }
        public float AnnualCasualLeave { get; set; }
        public float Other { get; set; }
    }

    public class PendingAppraisalInfo
    {
        public int EmployeeHrCode { get; set; }
        public string EmployeeFullName { get; set; } = string.Empty;
        public string EmployeeUnit { get; set; } = string.Empty;
        public string PendingWithManagerName { get; set; } = string.Empty;
        public string Department { get; set; } = string.Empty;
    }


    // --- START: ADD THESE NEW CLASSES AT THE END OF THE FILE ---

    /// <summary>
    /// ViewModel for the RejectedRequests view page.
    /// </summary>
    public class RejectedRequestsViewModel
    {
        public List<RejectedRequestInfo> RejectedRequests { get; set; } = new List<RejectedRequestInfo>();
        public string PageTitle { get; set; }
    }

    /// <summary>
    /// Holds information about a single rejected request.
    /// </summary>
    public class RejectedRequestInfo
    {
        public Guid SubmissionIdentifier { get; set; }
        public int EmployeeHrCode { get; set; }
        public string EmployeeFullName { get; set; }
        public string Department { get; set; }
        public string Unit { get; set; }
        public string Title { get; set; }
        public string RejectedByManagerName { get; set; }
        public DateTime? RejectionDate { get; set; }
        public string RejectionReason { get; set; }
        public string RequestType { get; set; } // "Promotion" or "Salary"
    }


    public class EmployeeStatusViewModel
    {
        public string PageTitle { get; set; }
        public List<EmployeeTableInfo> Employees { get; set; } = new List<EmployeeTableInfo>();
    }

    public class PendingAppraisalsViewModel
    {
        public string PageTitle { get; set; } = "Pending Appraisals";
        public List<PendingAppraisalInfo> PendingAppraisals { get; set; } = new List<PendingAppraisalInfo>();
    }

    // --- END: NEW CLASSES ---

    public class PendingPromotionInfo
    {
        public int EmployeeHrCode { get; set; }
        public string EmployeeFullName { get; set; } = string.Empty;
        public string CurrentLevel { get; set; } = string.Empty;
        public string NextLevel { get; set; } = string.Empty;
        public string CurrentApprover { get; set; } = string.Empty;
        public string Department { get; set; } = string.Empty;
        public string Unit { get; set; } = string.Empty;
        public DateTime? RecommendationDate { get; set; }
    }

    public class PendingSalaryAdjustmentInfo
    {
        public int EmployeeHrCode { get; set; }
        public string EmployeeFullName { get; set; } = string.Empty;
        public string CurrentLevel { get; set; } = string.Empty;
        public SalaryAdjustmentOption RequestedAdjustment { get; set; }
        public string CurrentApprover { get; set; } = string.Empty;
        public string Department { get; set; } = string.Empty;
        public string Unit { get; set; } = string.Empty;
        public DateTime? RecommendationDate { get; set; }
    }


    public class PendingPromotionsViewModel
    {
        public string PageTitle { get; set; } = "Pending Promotions";
        public List<PendingPromotionDetail> PendingPromotions { get; set; } = new List<PendingPromotionDetail>();
    }
    public class PendingSalaryAdjustmentsViewModel
    {
        public string PageTitle { get; set; } = "Pending Salary Adjustments";
        public List<PendingSalaryAdjustmentDetail> PendingSalaryAdjustments { get; set; } = new List<PendingSalaryAdjustmentDetail>();
    }

    public class PendingPromotionDetail
    {
        public Guid SubmissionIdentifier { get; set; }
        public int EmployeeHrCode { get; set; }
        public string EmployeeFullName { get; set; } = string.Empty;
        public string CurrentLevel { get; set; } = string.Empty;
        public string NextLevel { get; set; } = string.Empty;
        public string CurrentApprover { get; set; } = string.Empty;
        public string Department { get; set; } = string.Empty;
        public string Unit { get; set; } = string.Empty;
        public int CompetencyScore { get; set; }
        public int KpiScore { get; set; }
        public int AdherenceScore { get; set; }
        public int TotalScore { get; set; }
        public string PromotionJustification { get; set; } = string.Empty;
        public DateTime? RecommendationDate { get; set; }
        public string RecommendedBy { get; set; } = string.Empty;
    }

    public class PendingSalaryAdjustmentDetail
    {
        public Guid SubmissionIdentifier { get; set; }
        public int EmployeeHrCode { get; set; }
        public string EmployeeFullName { get; set; } = string.Empty;
        public string CurrentLevel { get; set; } = string.Empty;
        public SalaryAdjustmentOption RequestedAdjustment { get; set; }
        public string CurrentApprover { get; set; } = string.Empty;
        public string Department { get; set; } = string.Empty;
        public string Unit { get; set; } = string.Empty;
        public int CompetencyScore { get; set; }
        public int KpiScore { get; set; }
        public int AdherenceScore { get; set; }
        public int TotalScore { get; set; }
        public string AdjustmentJustification { get; set; } = string.Empty;
        public DateTime? RecommendationDate { get; set; }
        public string RecommendedBy { get; set; } = string.Empty;
    }
}