namespace Task_4.Asistant
{
    public class AssistantContracts
    {
        public sealed record AssistantAskRequest(
            string Question,
            IReadOnlyList<string> Moves
            );
    
        public sealed record AssistantAskResponse(
            string Answer,
            string Mode, 
            IReadOnlyList<string> Moves
        );

    }
}
