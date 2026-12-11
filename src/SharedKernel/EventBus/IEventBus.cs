using System;

namespace WarlordRhapsody.Events
{
    public interface IEventBus
    {
        void Subscribe<TEvent>(Action<TEvent> callback);
        void Unsubscribe<TEvent>(Action<TEvent> callback);
        void Publish<TEvent>(TEvent eventData);
    }
}
