using System.Collections.Generic;
using System;

namespace WarlordRhapsody.Events
{
    public class EventBus : IEventBus {

        private Dictionary<Type, List<Delegate>> _connections = new();

        public void Publish<TEvent>(TEvent eventData)
        {
            if (_connections.TryGetValue(typeof(TEvent), out var connectionList))
                // iterating over copy prevents bugs of subscriber
                // unsubscribing while iterating
                foreach (Delegate del in new List<Delegate>(connectionList))
                    if (del is Action<TEvent> action)
                        action(eventData);
        }

        public void Subscribe<TEvent>(Action<TEvent> callback)
        {
            if (!_connections.TryGetValue(typeof(TEvent), out var list))
                _connections[typeof(TEvent)] = list = new();

            if (!list.Contains(callback))
                list.Add(callback);
        }

        public void Unsubscribe<TEvent>(Action<TEvent> callback)
        {
            if (_connections.TryGetValue(typeof(TEvent), out var list))
                list.Remove(callback);
        }
    }
}
