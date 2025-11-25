namespace emp_demo5.ViewModels
{
    public class WorkStyleHypothesisTestViewModel
    {
        public double AnovaPValue { get; set; }
        public double ChiSquaredPValue { get; set; }
        public List<WorkStyleConfidenceInterval> ConfidenceIntervals { get; set; } = new List<WorkStyleConfidenceInterval>();
    }
}