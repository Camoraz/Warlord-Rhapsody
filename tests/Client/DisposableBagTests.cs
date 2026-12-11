using System;
using System.Collections.Generic;
using NUnit.Framework;

namespace WarlordRhapsody.Client.Tests
{
    public class DisposableBagTests
    {
        private sealed class Probe : IDisposable
        {
            private readonly string name;
            private readonly List<string> log;
            public Probe(string name, List<string> log) { this.name = name; this.log = log; }
            public void Dispose() => log.Add(name);
        }

        [Test]
        public void Items_Are_Disposed_In_Reverse_Order()
        {
            var log = new List<string>();
            var bag = new DisposableBag();
            bag.Add(new Probe("first", log));
            bag.Add(new Probe("second", log));

            bag.Dispose();

            CollectionAssert.AreEqual(new[] { "second", "first" }, log);
        }

        [Test]
        public void Disposing_Twice_Disposes_Each_Item_Once()
        {
            var log = new List<string>();
            var bag = new DisposableBag();
            bag.Add(new Probe("only", log));

            bag.Dispose();
            bag.Dispose();

            Assert.AreEqual(1, log.Count);
        }

        [Test]
        public void An_Item_Added_After_Dispose_Is_Disposed_Immediately()
        {
            var log = new List<string>();
            var bag = new DisposableBag();
            bag.Dispose();

            bag.Add(new Probe("late", log));

            CollectionAssert.AreEqual(new[] { "late" }, log);
        }
    }
}
