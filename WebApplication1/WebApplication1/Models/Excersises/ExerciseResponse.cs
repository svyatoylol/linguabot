namespace LinguaBot.Models.Exercises;

public class ExerciseResponse
{
    public Guid Id { get; set; }
    public Guid SessionId { get; set; }
    public string Type { get; set; } = "MultipleChoice";
    public string Category { get; set; } = "Grammar";
    public string Level { get; set; } = "A1-A2";
    public string LanguageCode { get; set; } = "en";
    public string Question { get; set; } = "";
    public List<string> Options { get; set; } = new();
    public string Explanation { get; set; } = "";
    public string? AudioText { get; set; }
    public int Order { get; set; }
    public bool IsAiGenerated { get; set; }
    public DateTime CreatedAt { get; set; }
    public int AttemptsCount { get; set; }
    public bool IsMastered { get; set; }
    public string? LastUserAnswer { get; set; }
    public DateTime? LastAttemptedAt { get; set; }
}
