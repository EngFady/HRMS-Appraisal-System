//emp_demo5/Models/UserPermission.cs

namespace emp_demo5.Models
{
    public class UserPermission
    {
        /// <summary>
        /// The unique ID and primary key for this permission entry.
        /// </summary>
        public int Id { get; set; }

        /// <summary>
        /// The foreign key linking to the User's Id.
        /// </summary>
        public int UserId { get; set; }

        /// <summary>
        /// The navigation property to access the full User object.
        /// </summary>
        public virtual User User { get; set; }

        /// <summary>
        /// The name of the controller this permission grants access to (e.g., "Finance").
        /// </summary>
        public string ControllerName { get; set; }
    }
}