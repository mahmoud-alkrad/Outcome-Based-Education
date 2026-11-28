namespace OBE.Models.Inputs
{
    // OBE-12: the only Course Goal (CLO) fields a client may post. Binding the CourseGoal entity let a client
    // set CreatedAt/UpdatedAt/Id and nested graphs (Course, Course.Program, ProgramGoalCourseGoals), which
    // CreateCourseGoal then inserted. Property names match the form fields sent by GetCourseGoals.cshtml.
    public class CourseGoalInput
    {
        // Used by UpdateCourseGoal to find the record; ignored by CreateCourseGoal (the database generates it).
        public int Id { get; set; }

        public int? CourseId { get; set; }

        public string? Code { get; set; }

        public string? DescriptionAr { get; set; }

        public string? DescriptionEn { get; set; }
    }
}
