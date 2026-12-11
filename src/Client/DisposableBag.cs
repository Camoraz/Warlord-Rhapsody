using System;
using System.Collections.Generic;

namespace WarlordRhapsody.Client
{
    /// <summary>
    /// Collects subscriptions (or any other <see cref="IDisposable"/>) so their owner can release
    /// them with a single Dispose. They are released in reverse order of registration. Adding to a
    /// bag that is already disposed disposes the item immediately, so nothing can slip through and
    /// outlive its owner.
    /// </summary>
    public sealed class DisposableBag : IDisposable
    {
        private readonly List<IDisposable> items = new();
        private bool disposed;

        public T Add<T>(T item) where T : IDisposable
        {
            if (disposed)
                item.Dispose();
            else
                items.Add(item);

            return item;
        }

        public void Dispose()
        {
            if (disposed)
                return;

            disposed = true;
            for (int i = items.Count - 1; i >= 0; i--)
                items[i].Dispose();
            items.Clear();
        }
    }
}
