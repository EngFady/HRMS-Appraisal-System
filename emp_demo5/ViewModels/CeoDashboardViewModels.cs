namespace emp_demo5.ViewModels
{
    public class CeoDashboardViewModel
    {
        public bool IsCompanyLevel { get; set; }
        public string? SelectedDepartment { get; set; }
        public string? SelectedCompany { get; set; } 


        // Overall Statistics
        public int TotalEmployeesEvaluated { get; set; }
        public double AverageCompanyScore { get; set; }
        public int TotalPromotionsApproved { get; set; }
        public int TotalPromotionsRejected { get; set; }
        public int TotalSalaryAdjustmentsApproved { get; set; }
        public int TotalSalaryAdjustmentsRejected { get; set; }



        /// <summary>
        /// The total monetary value of performance-based (rank) increases.
        /// </summary>
        public decimal TotalPerformanceIncreaseAmount { get; set; }

        /// <summary>
        /// The total monetary value of approved special salary adjustments (5%/10%).
        /// </summary>
        public decimal TotalSalaryAdjustmentAmount { get; set; }

        public decimal TotalPromotionIncreaseAmount { get; set; }

        /// <summary>
        /// The projected total payroll (Current Payroll + Total Increase Amount).
        /// </summary>
        public decimal ProjectedAnnualPayroll { get; set; }


        public decimal TotalBaseSalaryBefore { get; set; }

        public decimal TotalAllowanceBefore { get; set; }

        public decimal TotalSalaryBefore { get; set; }

        public decimal TotalNewSalaryAfter { get; set; }

        public decimal TotalNewAllowanceAfter { get; set; }
        // Performance Distribution
        public Dictionary<string, int> PerformanceDistribution { get; set; } = new();

        // Department Breakdown (Company Level Only)
        public List<CeoDepartmentSummary> DepartmentBreakdown { get; set; } = new();

        // Top Performers
        //public List<CeoEmployeeScoreInfo> TopPerformers { get; set; } = new();
        //public List<CeoEmployeeScoreInfo> LowestPerformers { get; set; }
        //public Dictionary<string, int> EmployeeCountByRating { get; set; } = new();

        public List<CeoEmployeeScoreInfo> TopPerformers { get; set; } = new();
        public List<CeoEmployeeScoreInfo> LowestPerformers { get; set; } = new();
        public List<CeoDepartmentSalarySummary> DepartmentSalaryBreakdown { get; set; } = new();
        public List<string> AllDepartments { get; set; } = new();

        // Salary Details
        public List<CeoEmployeeSalaryDetail> SalaryDetails { get; set; } = new();
        public decimal TotalSalaryIncreaseAmount { get; set; }
        public List<string> AllLevels { get; set; } = new();
    }

    public class CeoDepartmentSummary
    {
        public string DepartmentName { get; set; } = string.Empty;
        public int TotalEmployees { get; set; }
        public int EmployeesEvaluated { get; set; }
        public double AverageScore { get; set; }
        public int PromotionsApproved { get; set; }
        public int PromotionsRejected { get; set; }
        public int SalaryAdjustmentsApproved { get; set; }
        public int SalaryAdjustmentsRejected { get; set; }
    }

    public class CeoEmployeeScoreInfo
    {
        public int HrCode { get; set; }
        public string FullName { get; set; } = string.Empty;
        public string Department { get; set; } = string.Empty;
        public string Unit { get; set; } = string.Empty;
        public string Title { get; set; } = string.Empty;
        public string Level { get; set; } = string.Empty;
        public int CompetencyScore { get; set; }
        public int KpiScore { get; set; }
        public int AdherenceScore { get; set; }
        public int TotalScore { get; set; }
        public string PerformanceRank { get; set; } = string.Empty;
    }

    public class CeoEmployeeSalaryDetail
    {
        public int HrCode { get; set; }
        public string FullName { get; set; } = string.Empty;
        public string Department { get; set; } = string.Empty;
        public string Unit { get; set; } = string.Empty; // <-- ADDED
        public string Title { get; set; } = string.Empty;
        public string Level { get; set; } = string.Empty;

        // Salary Information
        public decimal BaseSalary { get; set; }
        public decimal Allowance { get; set; }    // <-- ADDED

        // Salary Adjustment (from approved requests 5% or 10%)
        public decimal SalaryAdjustmentRate { get; set; }
        public decimal SalaryAdjustmentAmount { get; set; }

        // Performance-based increase (max 20%)
        public int PerformanceScore { get; set; }
        public string PerformanceRank { get; set; } = string.Empty;
        public decimal PerformanceIncreaseRate { get; set; }
        public decimal PerformanceIncreaseAmount { get; set; }
        public decimal PromotionIncreaseRate { get; set; }
        public decimal PromotionIncreaseAmount { get; set; }

        // Total
        public decimal TotalIncreaseRate { get; set; }
        public decimal TotalIncreaseAmount { get; set; }
        public decimal NewSalary { get; set; }
        public decimal NewAllowance { get; set; }      // <-- ADDED

        // Promotion Info
        public bool PromotionApproved { get; set; }
        public string? PromotionRecommendedBy { get; set; }
        public string PromotionTo { get; set; } = string.Empty; // <-- ADDED
    }


    // adding the view model for the totoal employees card 
    public class CeoEvaluatedEmployeeInfo
    {
        public int HrCode { get; set; }
        public string FullName { get; set; } = string.Empty;
        public string? SubUnitManager { get; set; }
        public string? UnitManager { get; set; }
        public string? DepartmentManager { get; set; }
        public string? TopLevelManager { get; set; }
        public string? SecondTopLevelManager { get; set; }

    }

    // In: CeoDashboardViewModels.cs
    // Add this new class at the bottom of the file, inside the namespace.

    /// <summary>
    /// ViewModel for the "Approved Promotions" modal table on the CEO Dashboard.
    /// </summary>
    public class CeoApprovedPromotionInfo
    {
        public string FullName { get; set; } = string.Empty;
        public string RecommendedBy { get; set; } = string.Empty;
        public string ApprovedBy { get; set; } = string.Empty;
        public int TotalScore { get; set; }
        public string PerformanceRank { get; set; } = string.Empty;
    }



    public class CeoApprovedSalaryAdjustmentInfo
    {
        public string FullName { get; set; }
        public decimal TotalScore { get; set; }
        public string PerformanceRank { get; set; }
        public string RecommendedBy { get; set; }
        public string ApprovedBy { get; set; }
        public decimal AdjustmentPercentage { get; set; }
        public decimal AdjustmentAmount { get; set; }
        public decimal BaseSalary { get; set; }
        public decimal NewSalary { get; set; }
    }

    public class CeoRejectedPromotionInfo
    {
        public string FullName { get; set; }
        public decimal TotalScore { get; set; }
        public string PerformanceRank { get; set; }
        public string RecommendedBy { get; set; }
        public string RejectedBy { get; set; }
        public string RejectionReason { get; set; }
        public DateTime? RejectionDate { get; set; }
    }
    public class CeoRejectedSalaryAdjustmentInfo
    {
        public string FullName { get; set; }
        public decimal TotalScore { get; set; }
        public string PerformanceRank { get; set; }
        public string RecommendedBy { get; set; }
        public string RejectedBy { get; set; }
        public string RejectionReason { get; set; }
        public DateTime? RejectionDate { get; set; }
        public decimal RequestedAdjustmentPercentage { get; set; }
        public decimal BaseSalary { get; set; }
        public decimal RequestedAdjustmentAmount { get; set; }
    }
    // Add this to CeoDashboardViewModels.cs
    public class CeoYearlyIncreasingInfo
    {
        public string FullName { get; set; } = string.Empty;
        public int TotalScore { get; set; }
        public string PerformanceRank { get; set; } = string.Empty;
        public decimal PerformanceIncreaseRate { get; set; }
        public decimal PerformanceIncreaseAmount { get; set; }
    }

    // Add this to CeoDashboardViewModels.cs
    public class CeoSalaryAdjustmentInfo
    {
        public string FullName { get; set; } = string.Empty;
        public int TotalScore { get; set; }
        public string PerformanceRank { get; set; } = string.Empty;
        public decimal SalaryAdjustmentRate { get; set; }
        public decimal SalaryAdjustmentAmount { get; set; }
        public decimal BaseSalary { get; set; }
        public string RecommendedBy { get; set; } = string.Empty;
    }

    // Add this to CeoDashboardViewModels.cs
    public class CeoProjectedPayrollInfo
    {
        public string FullName { get; set; } = string.Empty;
        public string Department { get; set; } = string.Empty;
        public string Title { get; set; } = string.Empty;

        public decimal BaseSalary { get; set; }
        public decimal Allowance { get; set; } // <-- ADDED

        public decimal SalaryAdjustmentAmount { get; set; }
        public decimal PerformanceIncreaseAmount { get; set; }
        public decimal PromotionIncreaseAmount { get; set; }
        public decimal TotalIncreaseAmount { get; set; }

        public decimal NewSalary { get; set; }
        public decimal NewAllowance { get; set; } // <-- ADDED

        public int TotalScore { get; set; }
        public string PerformanceRank { get; set; } = string.Empty;
        public string PromotionTo { get; set; } = string.Empty; // <-- ADDED
    }
    public class CeoDepartmentSalarySummary
    {
        public string DepartmentName { get; set; } = string.Empty;
        public decimal TotalProjectedSalary { get; set; }
    }

    public class CeoEmployeeSalaryPlotPoint
    {
        public int HrCode { get; set; }
        public string FullName { get; set; } = string.Empty;
        public decimal NewSalary { get; set; }
    }
}