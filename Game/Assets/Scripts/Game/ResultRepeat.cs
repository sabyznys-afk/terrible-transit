namespace TerribleTransit.Game
{
    /// <summary>When to say something that stands for as long as a result screen does: at once, then every so often.</summary>
    public sealed class ResultRepeat
    {
        readonly float _every;
        float _wait;

        public ResultRepeat(float everySeconds) { _every = everySeconds; }

        public bool Due(bool standing, float dt)
        {
            if (!standing) { _wait = 0f; return false; }
            _wait -= dt;
            if (_wait > 0f) return false;
            _wait = _every;
            return true;
        }
    }
}
