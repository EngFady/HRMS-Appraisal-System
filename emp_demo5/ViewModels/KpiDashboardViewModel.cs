// Models/ViewModels/KpiDashboardViewModel.cs
using System.Collections.Generic;
using emp_demo5.Models;
namespace emp_demo5.ViewModels
{
    public class KpiDashboardViewModel
    {
        public string DepartmentName { get; set; }
        public int TotalKpis { get; set; }
        public ChartDataModel KpisPerTitleChart { get; set; }
        public ChartDataModel KpisPerTagChart { get; set; }
        public List<KeyValuePair<string, int>> Top10FrequentKpis { get; set; }
        public Dictionary<string, string> MostFrequentKpiPerTitle { get; set; }
        public List<Kpi> AllDepartmentKpis { get; set; }
    }
}