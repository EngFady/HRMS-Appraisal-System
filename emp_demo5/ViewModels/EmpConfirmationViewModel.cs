using Microsoft.AspNetCore.Mvc.Rendering;
using System;
using System.Collections.Generic;

namespace emp_demo5.ViewModels
{
    /// <summary>
    /// Defines the possible states for the employee confirmation page.
    /// </summary>
    public enum ConfirmationStatus
    {
        /// <summary>
        /// For Admin users to select an evaluation from the list.
        /// </summary>
        SelectEvaluation,
        /// <summary>
        /// For an employee whose evaluation is ready to be viewed and confirmed.
        /// </summary>
        EvaluationReady,
        /// <summary>
        /// For an employee whose manager has not yet submitted their evaluation.
        /// </summary>
        NoEvaluationPending
    }

    public class EmpConfirmationViewModel
    {
        public List<SelectListItem> PendingEvaluations { get; set; }
        public Guid? SelectedSubmissionId { get; set; }
        public FormReportViewModel? EvaluationDetails { get; set; }
        public bool IsUserAdmin { get; set; }

        /// <summary>
        /// Gets or sets the current status to be rendered by the view.
        /// </summary>
        public ConfirmationStatus Status { get; set; }

        /// <summary>
        /// The name of the logged-in employee, used for personalized messages.
        /// </summary>
        public string EmployeeName { get; set; }

        public EmpConfirmationViewModel()
        {
            PendingEvaluations = new List<SelectListItem>();
            EmployeeName = string.Empty;
        }
    }
}

