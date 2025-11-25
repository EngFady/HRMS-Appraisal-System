namespace emp_demo5.ViewModels
{
    public class PendingAppraisalViewModel
    {
        public int EmployeeHrCode { get; set; }
        public string EmployeeFullName { get; set; } = string.Empty;
        public string Department { get; set; } = string.Empty;
        public string EmployeeUnit { get; set; } = string.Empty;
        public string PendingWithManagerName { get; set; } = string.Empty;
    }
}