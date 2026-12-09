using System;
using System.Collections.Generic;

namespace TerribleTransit.Contracts
{
    public interface IInputService { bool Pressed(string action, PlayerId playerId); string GlyphFor(string action); }
    public interface IUiBus { void Publish(string topic, object payload); IDisposable Subscribe(string topic, Action<object> handler); }
    public interface ILocalization { string T(string key); string Language { get; set; } }
    public interface IAudioService { void Play(string actionId, Float3 position); void SetMusicIntensity(float chaos); }
    public interface ITelemetry { bool Enabled { get; } void Event(string name, IReadOnlyDictionary<string, string> data); }
}
