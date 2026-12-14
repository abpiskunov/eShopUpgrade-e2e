using System;
using System.Collections.Generic;
using System.Linq;
using eShopLegacy.Catalog.Seeding;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace eShopLegacy.Shared.Tests.Catalog;

[TestClass]
public sealed class HiLoSequenceGeneratorTests
{
    [TestMethod]
    public void Generators_sharing_one_sequence_do_not_collide()
    {
        var reservoir = new DeterministicHiValueReservoir(0, 10, 20, 30);
        var first = new CatalogItemHiLoSequence();
        var second = new CatalogItemHiLoSequence();
        var allocated = new List<int>();

        for (var i = 0; i < 20; i++)
        {
            var generator = i % 2 == 0 ? first : second;
            allocated.Add(generator.GetNextValue(reservoir.Reserve));
        }

        var expected = Enumerable.Range(0, 20).ToArray();
        CollectionAssert.AreEqual(expected, allocated.OrderBy(v => v).ToArray());
        Assert.AreEqual(expected.Length, allocated.Distinct().Count(), "Sequence allocations must remain unique.");
    }

    [TestMethod]
    public void Generator_restarts_without_reusing_previous_block()
    {
        var reservoir = new DeterministicHiValueReservoir(0, 10, 20);
        var first = new CatalogItemHiLoSequence();
        var initial = new List<int>();
        for (var i = 0; i < 12; i++)
        {
            initial.Add(first.GetNextValue(reservoir.Reserve));
        }

        var restarted = new CatalogItemHiLoSequence();
        var resumed = new List<int>();
        for (var i = 0; i < 5; i++)
        {
            resumed.Add(restarted.GetNextValue(reservoir.Reserve));
        }

        Assert.IsTrue(initial.Max() < resumed.Min(), "Restarted generator must advance to the next reserved block.");
    }

    [TestMethod]
    public void Overflow_is_reported_when_block_exceeds_int32_max()
    {
        var nearMax = new DeterministicHiValueReservoir(int.MaxValue - 5);
        var generator = new CatalogItemHiLoSequence();

        Assert.ThrowsException<OverflowException>(() => generator.GetNextValue(nearMax.Reserve));
    }

    [TestMethod]
    public void Negative_hi_values_are_rejected()
    {
        var reservoir = new DeterministicHiValueReservoir(-1, 10);
        var generator = new CatalogItemHiLoSequence();

        Assert.ThrowsException<InvalidOperationException>(() => generator.GetNextValue(reservoir.Reserve));
    }

    [TestMethod]
    public void Exhausted_allocator_surfaces_error()
    {
        var reservoir = new DeterministicHiValueReservoir(0);
        var generator = new CatalogItemHiLoSequence();

        for (var i = 0; i < 10; i++)
        {
            generator.GetNextValue(reservoir.Reserve);
        }

        Assert.ThrowsException<InvalidOperationException>(() => generator.GetNextValue(reservoir.Reserve));
    }

    private sealed class DeterministicHiValueReservoir
    {
        private readonly Queue<int> _hiValues;

        public DeterministicHiValueReservoir(params int[] values)
        {
            _hiValues = new Queue<int>(values);
        }

        public int Reserve()
        {
            if (_hiValues.Count == 0)
            {
                throw new InvalidOperationException("No additional hi values are available.");
            }

            return _hiValues.Dequeue();
        }
    }
}
