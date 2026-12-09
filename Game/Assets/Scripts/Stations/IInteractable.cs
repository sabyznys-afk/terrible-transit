using TerribleTransit.Contracts;

namespace TerribleTransit.Stations
{
    /// <summary>Anything a player can interact with (station, door lever, pickup). Never throws for expected failures: returns Result.</summary>
    public interface IInteractable
    {
        string PromptKey { get; }                      // string-table key, never display text (L01 no-hardcoded-text rule)
        bool CanInteract(PlayerId player);
        Result Interact(PlayerId player);
    }

    /// <summary>Input abstraction for interactions, built on the frozen IInputService contract.</summary>
    public sealed class InteractionInput
    {
        public const string InteractAction = "Interact";
        readonly IInputService _input;
        public InteractionInput(IInputService input) { _input = input ?? throw new System.ArgumentNullException(nameof(input)); }
        public bool InteractPressed(PlayerId player) => _input.Pressed(InteractAction, player);
        public string InteractGlyph() => _input.GlyphFor(InteractAction);
    }
}