namespace WarlordRhapsody.Lobbies.Domain
{
    /// <summary>
    /// Why a lobby operation was refused. Mirrors GameError in the gameplay kernel: a refusal is a
    /// value, not an exception, and a refused operation changes nothing and raises no events.
    /// </summary>
    public abstract record LobbyError;

    public readonly struct Result
    {
        public LobbyError Error { get; }
        public bool IsSuccess => Error == null;

        private Result(LobbyError error) => Error = error;

        public static Result Ok() => default;
        public static Result Fail(LobbyError error) => new(error);
    }

    public readonly struct Result<T>
    {
        public T Value { get; }
        public LobbyError Error { get; }
        public bool IsSuccess => Error == null;

        private Result(T value, LobbyError error)
        {
            Value = value;
            Error = error;
        }

        public static Result<T> Ok(T value) => new(value, null);
        public static Result<T> Fail(LobbyError error) => new(default, error);

        public static implicit operator Result(Result<T> r) =>
            r.IsSuccess ? Result.Ok() : Result.Fail(r.Error);
    }
}
