namespace OBE.Models.Inputs
{
    // The only fields the CLO suggestion form may post. The course is checked against the instructor's assignments.
    public class SuggestClosInput
    {
        public int CourseId { get; set; }

        public string? Description { get; set; }

        /// <summary>Optional: topics, tools, prerequisites and similar.</summary>
        public string? Details { get; set; }

        /// <summary>Bloom levels to use (OutcomeAssistantService.BloomLevels).</summary>
        public List<string?>? Levels { get; set; }

        /// <summary>Suggestions the instructor kept or rejected, so that new ones do not repeat them.</summary>
        public List<string?>? Avoid { get; set; }
    }

    // The CLO's text and course are read from the database, never from the browser.
    public class ReviewCloInput
    {
        public int CourseGoalId { get; set; }

        /// <summary>Optional course description that helps the review.</summary>
        public string? Description { get; set; }
    }
}
