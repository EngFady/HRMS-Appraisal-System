using System.Collections.Generic;

namespace emp_demo5.ViewModels
{
    public class WorkStyleCocktailChartData
    {
        public List<string> Labels { get; set; } = new List<string>();
        public List<double> MedianTotalScores { get; set; } = new List<double>();
        public List<float> AverageWfhRatios { get; set; } = new List<float>();
        public List<float> AverageWfoRatios { get; set; } = new List<float>();
        public List<int> EmployeeCounts { get; set; } = new List<int>();
    }
}