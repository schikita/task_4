namespace Task_4.Assistant
{
    public sealed class AssistantOptions
    {
        public string? ApiKey { get; set; }
        public string BaseUrl { get; set; } = "https://api.openai.com/v1/chat/completions";
        public string Model { get; set; } = "gpt-4o-mini";
    }
}
