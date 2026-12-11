using System.Linq;
using NUnit.Framework;
using WarlordRhapsody.Lobbies.Domain;

namespace WarlordRhapsody.Lobbies.Tests
{
    /// <summary>Assertions for <see cref="Result"/> that print the error when they fail.</summary>
    public static class Check
    {
        public static void Ok(Result result) =>
            Assert.IsTrue(result.IsSuccess, $"Expected success but got {result.Error}");

        public static T Ok<T>(Result<T> result)
        {
            Assert.IsTrue(result.IsSuccess, $"Expected success but got {result.Error}");
            return result.Value;
        }

        /// <summary>Asserts the operation was refused with <typeparamref name="TError"/> and returns the error.</summary>
        public static TError Fails<TError>(Result result) where TError : LobbyError
        {
            Assert.IsFalse(result.IsSuccess, $"Expected {typeof(TError).Name} but the operation succeeded");
            Assert.IsInstanceOf<TError>(result.Error);
            return (TError)result.Error;
        }

        public static TError Fails<TError, T>(Result<T> result) where TError : LobbyError =>
            Fails<TError>((Result)result);

        /// <summary>The lobby's occupant account names by slot, e.g. ["alice", "bob", null, null].</summary>
        public static string[] Seating(Lobby lobby) =>
            lobby.Slots.Select(s => s.IsOccupied ? s.Occupant.Value : null).ToArray();
    }
}
