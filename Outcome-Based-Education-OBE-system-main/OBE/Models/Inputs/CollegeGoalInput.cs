namespace OBE.Models.Inputs
{
    // OBE-12: the only College Goal fields a client may post. Binding the CollegeGoal entity let a client
    // set Id/CreatedAt/UpdatedAt and the CollegeGoalProgramGoals collection. The program goal link is posted
    // separately as programGoalId. Property names match the form fields sent by GetAllCollage.cshtml.
    public class CollegeGoalInput
    {
        // Used by UpdateCollage to find the record; ignored by CreateCollage (the database generates it).
        public int Id { get; set; }

        public string? Code { get; set; }

        public string? TitleAr { get; set; }

        public string? TitleEn { get; set; }

        public string? DescriptionAr { get; set; }

        public string? DescriptionEn { get; set; }
    }
}
