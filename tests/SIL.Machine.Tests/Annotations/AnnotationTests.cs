using NUnit.Framework;
using SIL.Machine.DataStructures;
using SIL.Machine.FeatureModel;

namespace SIL.Machine.Annotations;

[TestFixture]
public class AnnotationTests
{
    [Test]
    public void Add()
    {
        var annList = new AnnotationList<int>();
        // add without subsumption
        // add to empty list
        var a = new Annotation<int>(Range<int>.Create(49, 50), FeatureStruct.New().Value);
        annList.Add(a, false);
        Assert.That(annList.Count, Is.EqualTo(1));
        Assert.That(annList.First, Is.SameAs(a));
        // add to beginning of list
        a = new Annotation<int>(Range<int>.Create(0, 1), FeatureStruct.New().Value);
        annList.Add(a, false);
        Assert.That(annList.Count, Is.EqualTo(2));
        Assert.That(annList.First, Is.SameAs(a));
        // add to end of list
        a = new Annotation<int>(Range<int>.Create(99, 100), FeatureStruct.New().Value);
        annList.Add(a, false);
        Assert.That(annList.Count, Is.EqualTo(3));
        Assert.That(annList.Last, Is.SameAs(a));
        // add to middle of list
        a = new Annotation<int>(Range<int>.Create(24, 25), FeatureStruct.New().Value);
        annList.Add(a, false);
        Assert.That(annList.Count, Is.EqualTo(4));
        Assert.That(annList.ElementAt(1), Is.SameAs(a));
        // add containing annotation
        a = new Annotation<int>(Range<int>.Create(0, 100), FeatureStruct.New().Value);
        annList.Add(a, false);
        Assert.That(annList.Count, Is.EqualTo(5));
        Assert.That(annList.First(), Is.SameAs(a));
        // add contained annotation
        a = new Annotation<int>(Range<int>.Create(9, 10), FeatureStruct.New().Value);
        annList.Add(a, false);
        Assert.That(annList.Count, Is.EqualTo(6));
        Assert.That(annList.ElementAt(2), Is.SameAs(a));

        annList.Clear();

        // add with subsumption
        // add to empty list
        a = new Annotation<int>(Range<int>.Create(49, 50), FeatureStruct.New().Value);
        annList.Add(a);
        Assert.That(annList.Count, Is.EqualTo(1));
        Assert.That(annList.First, Is.SameAs(a));
        // add to beginning of list
        a = new Annotation<int>(Range<int>.Create(0, 1), FeatureStruct.New().Value);
        annList.Add(a);
        Assert.That(annList.Count, Is.EqualTo(2));
        Assert.That(annList.First, Is.SameAs(a));
        // add to end of list
        a = new Annotation<int>(Range<int>.Create(99, 100), FeatureStruct.New().Value);
        annList.Add(a);
        Assert.That(annList.Count, Is.EqualTo(3));
        Assert.That(annList.Last, Is.SameAs(a));
        // add to middle of list
        a = new Annotation<int>(Range<int>.Create(24, 25), FeatureStruct.New().Value);
        annList.Add(a);
        Assert.That(annList.Count, Is.EqualTo(4));
        Assert.That(annList.ElementAt(1), Is.SameAs(a));
        // add containing annotation
        a = new Annotation<int>(Range<int>.Create(0, 100), FeatureStruct.New().Value);
        annList.Add(a);
        Assert.That(annList.Count, Is.EqualTo(1));
        Assert.That(annList.First(), Is.SameAs(a));
        Assert.That(a.Children.Count, Is.EqualTo(4));
        // add contained annotation
        a = new Annotation<int>(Range<int>.Create(9, 10), FeatureStruct.New().Value);
        annList.Add(a);
        Assert.That(annList.Count, Is.EqualTo(1));
        Assert.That(annList.First.Children.Count, Is.EqualTo(5));
        Assert.That(annList.First.Children.ElementAt(1), Is.SameAs(a));

        annList.Clear();

        annList.Add(0, 1, FeatureStruct.New().Value);
        annList.Add(1, 2, FeatureStruct.New().Value);
        annList.Add(2, 3, FeatureStruct.New().Value);
        annList.Add(3, 4, FeatureStruct.New().Value);
        annList.Add(4, 5, FeatureStruct.New().Value);
        annList.Add(5, 6, FeatureStruct.New().Value);
        Assert.That(annList.Count, Is.EqualTo(6));
        a = new Annotation<int>(Range<int>.Create(1, 5), FeatureStruct.New().Value);
        a.Children.Add(1, 3, FeatureStruct.New().Value);
        a.Children.Add(3, 5, FeatureStruct.New().Value);
        Assert.That(a.Children.Count, Is.EqualTo(2));
        annList.Add(a);
        Assert.That(annList.Count, Is.EqualTo(3));
        Assert.That(annList.ElementAt(1), Is.SameAs(a));
        Assert.That(a.Children.Count, Is.EqualTo(2));
        Assert.That(a.Children.First.Children.Count, Is.EqualTo(2));
        Assert.That(a.Children.Last.Children.Count, Is.EqualTo(2));
    }

    [Test]
    public void Remove()
    {
        var annList = new AnnotationList<int>();
        annList.Add(0, 1, FeatureStruct.New().Value);
        annList.Add(9, 10, FeatureStruct.New().Value);
        annList.Add(24, 25, FeatureStruct.New().Value);
        annList.Add(49, 50, FeatureStruct.New().Value);
        annList.Add(99, 100, FeatureStruct.New().Value);

        annList.Remove(annList.First);
        Assert.That(annList.Count, Is.EqualTo(4));
        Assert.That(annList.First.Range, Is.EqualTo(Range<int>.Create(9, 10)));

        annList.Remove(annList.Last);
        Assert.That(annList.Count, Is.EqualTo(3));
        Assert.That(annList.Last.Range, Is.EqualTo(Range<int>.Create(49, 50)));

        annList.Remove(annList.First.Next);
        Assert.That(annList.Count, Is.EqualTo(2));
        annList.Remove(annList.First);
        Assert.That(annList.Count, Is.EqualTo(1));
        annList.Remove(annList.First);
        Assert.That(annList.Count, Is.EqualTo(0));

        annList.Add(0, 1, FeatureStruct.New().Value);
        annList.Add(9, 10, FeatureStruct.New().Value);
        annList.Add(49, 50, FeatureStruct.New().Value);
        annList.Add(69, 70, FeatureStruct.New().Value);
        annList.Add(99, 100, FeatureStruct.New().Value);
        annList.Add(0, 49, FeatureStruct.New().Value);
        annList.Add(51, 100, FeatureStruct.New().Value);

        annList.Remove(annList.First);
        Assert.That(annList.Count, Is.EqualTo(4));
        annList.Remove(annList.Last, false);
        Assert.That(annList.Count, Is.EqualTo(3));
    }

    [Test]
    public void Find()
    {
        var annList = new AnnotationList<int>();
        annList.Add(1, 2, FeatureStruct.New().Value);
        annList.Add(9, 10, FeatureStruct.New().Value);
        annList.Add(24, 25, FeatureStruct.New().Value);
        annList.Add(49, 50, FeatureStruct.New().Value);
        annList.Add(99, 100, FeatureStruct.New().Value);
        annList.Add(99, 100, FeatureStruct.New().Value);
        annList.Add(new Annotation<int>(Range<int>.Create(20, 70), FeatureStruct.New().Value), false);

        Annotation<int> result;
        Assert.That(annList.Find(0, out result), Is.False);
        Assert.That(result, Is.SameAs(annList.Begin));

        Assert.That(annList.Find(1, out result), Is.True);
        Assert.That(result, Is.SameAs(annList.First));

        Assert.That(annList.Find(100, out result), Is.False);
        Assert.That(result, Is.SameAs(annList.Last));

        Assert.That(annList.Find(101, out result), Is.False);
        Assert.That(result, Is.SameAs(annList.Last));

        Assert.That(annList.Find(30, out result), Is.False);
        Assert.That(result, Is.SameAs(annList.ElementAt(3)));

        Assert.That(annList.Find(9, out result), Is.True);
        Assert.That(result, Is.SameAs(annList.First.Next));

        Assert.That(annList.Find(101, Direction.RightToLeft, out result), Is.False);
        Assert.That(result, Is.SameAs(annList.End));

        Assert.That(annList.Find(100, Direction.RightToLeft, out result), Is.True);
        Assert.That(result, Is.SameAs(annList.Last));

        Assert.That(annList.Find(1, Direction.RightToLeft, out result), Is.False);
        Assert.That(result, Is.SameAs(annList.First));

        Assert.That(annList.Find(0, Direction.RightToLeft, out result), Is.False);
        Assert.That(result, Is.SameAs(annList.First));

        Assert.That(annList.Find(15, Direction.RightToLeft, out result), Is.False);
        Assert.That(result, Is.SameAs(annList.ElementAt(2)));

        Assert.That(annList.Find(10, Direction.RightToLeft, out result), Is.True);
        Assert.That(result, Is.SameAs(annList.First.Next));
    }

    [Test]
    public void GetNodes()
    {
        var annList = new AnnotationList<int>();
        annList.Add(1, 2, FeatureStruct.New().Value);
        annList.Add(9, 10, FeatureStruct.New().Value);
        annList.Add(24, 25, FeatureStruct.New().Value);
        annList.Add(49, 50, FeatureStruct.New().Value);
        annList.Add(99, 100, FeatureStruct.New().Value);
        annList.Add(new Annotation<int>(Range<int>.Create(20, 70), FeatureStruct.New().Value), false);

        Assert.That(annList.GetNodes(0, 1).Any(), Is.False);

        Assert.That(annList.GetNodes(100, 101).Any(), Is.False);

        Annotation<int>[] anns = annList.GetNodes(8, 52).ToArray();
        Assert.That(anns.Length, Is.EqualTo(3));
        Assert.That(anns[0], Is.EqualTo(annList.First.Next));
        Assert.That(anns[2], Is.EqualTo(annList.Last.Prev));

        anns = annList.GetNodes(9, 10).ToArray();
        Assert.That(anns.Length, Is.EqualTo(1));
        Assert.That(anns[0], Is.EqualTo(annList.First.Next));

        anns = annList.GetNodes(0, 200).ToArray();
        Assert.That(anns.Length, Is.EqualTo(6));
    }

    [Test]
    public void FindDepthFirst()
    {
        var annList = new AnnotationList<int>();
        annList.Add(1, 2, FeatureStruct.New().Value);
        annList.Add(9, 10, FeatureStruct.New().Value);
        annList.Add(49, 50, FeatureStruct.New().Value);
        annList.Add(69, 70, FeatureStruct.New().Value);
        annList.Add(99, 100, FeatureStruct.New().Value);
        annList.Add(1, 49, FeatureStruct.New().Value);
        annList.Add(51, 100, FeatureStruct.New().Value);

        Annotation<int> result;
        Assert.That(annList.FindDepthFirst(0, out result), Is.False);
        Assert.That(result, Is.EqualTo(annList.Begin));

        Assert.That(annList.FindDepthFirst(100, out result), Is.False);
        Assert.That(result, Is.EqualTo(annList.Last));

        Assert.That(annList.FindDepthFirst(1, out result), Is.True);
        Assert.That(result, Is.EqualTo(annList.First));

        Assert.That(annList.FindDepthFirst(8, out result), Is.False);
        Assert.That(result, Is.EqualTo(annList.First.Children.First));

        Assert.That(annList.FindDepthFirst(99, out result), Is.True);
        Assert.That(result, Is.EqualTo(annList.Last.Children.Last));

        Assert.That(annList.FindDepthFirst(49, out result), Is.True);
        Assert.That(result, Is.EqualTo(annList.First.Next));

        Assert.That(annList.FindDepthFirst(101, Direction.RightToLeft, out result), Is.False);
        Assert.That(result, Is.EqualTo(annList.End));

        Assert.That(annList.FindDepthFirst(1, Direction.RightToLeft, out result), Is.False);
        Assert.That(result, Is.EqualTo(annList.First));

        Assert.That(annList.FindDepthFirst(100, Direction.RightToLeft, out result), Is.True);
        Assert.That(result, Is.EqualTo(annList.Last));

        Assert.That(annList.FindDepthFirst(71, Direction.RightToLeft, out result), Is.False);
        Assert.That(result, Is.EqualTo(annList.Last.Children.Last));

        Assert.That(annList.FindDepthFirst(2, Direction.RightToLeft, out result), Is.True);
        Assert.That(result, Is.EqualTo(annList.First.Children.First));

        Assert.That(annList.FindDepthFirst(50, Direction.RightToLeft, out result), Is.True);
        Assert.That(result, Is.EqualTo(annList.Last.Prev));
    }

    // Annotations with equal ranges are ordered by insertion; a removed annotation forgets its old position.
    [Test]
    public void Add_EqualRanges_OrderedByInsertionWhateverTheSkipListLevels()
    {
        for (int trial = 0; trial < 200; trial++)
        {
            var annList = new AnnotationList<int>();
            var expected = new List<Annotation<int>>();
            for (int i = 0; i < 12; i++)
            {
                var ann = new Annotation<int>(Range<int>.Create(3, 4), FeatureStruct.New().Value);
                annList.Add(ann, false);
                expected.Add(ann);
            }

            // moving annotations to the end of the tie group, as rules do when they re-add a node
            foreach (int i in new[] { 2, 7, 0, 7 })
            {
                Annotation<int> ann = expected[i];
                Assert.That(ann.Remove(false), Is.True);
                annList.Add(ann, false);
                expected.RemoveAt(i);
                expected.Add(ann);
            }

            Assert.That(annList.ToArray(), Is.EqualTo(expected), $"trial {trial}");
        }
    }

    [Test]
    public void Add_AnnotationMovedBetweenLists_OrderedByInsertionIntoTheNewList()
    {
        for (int trial = 0; trial < 200; trial++)
        {
            var first = new AnnotationList<int>();
            var second = new AnnotationList<int>();
            var movers = new List<Annotation<int>>();
            for (int i = 0; i < 6; i++)
            {
                var ann = new Annotation<int>(Range<int>.Create(0, 1), FeatureStruct.New().Value);
                first.Add(ann, false);
                movers.Add(ann);
            }
            var resident = new Annotation<int>(Range<int>.Create(0, 1), FeatureStruct.New().Value);
            second.Add(resident, false);

            for (int i = movers.Count - 1; i >= 0; i--)
                second.Add(movers[i], false);

            var expected = new List<Annotation<int>> { resident };
            for (int i = movers.Count - 1; i >= 0; i--)
                expected.Add(movers[i]);
            Assert.That(second.ToArray(), Is.EqualTo(expected), $"trial {trial}");
        }
    }

    [Test]
    public void Find_EqualRanges_ReturnsFirstOfTheTiedAnnotations()
    {
        for (int trial = 0; trial < 200; trial++)
        {
            var annList = new AnnotationList<int>();
            annList.Add(Range<int>.Create(0, 1), FeatureStruct.New().Value);
            var tied = new List<Annotation<int>>();
            for (int i = 0; i < 12; i++)
            {
                var ann = new Annotation<int>(Range<int>.Create(5, 6), FeatureStruct.New().Value);
                annList.Add(ann, false);
                tied.Add(ann);
            }
            annList.Add(Range<int>.Create(9, 10), FeatureStruct.New().Value);

            var probe = new Annotation<int>(Range<int>.Create(5, 6), FeatureStruct.New().Value);
            Assert.That(annList.Find(probe, out Annotation<int> result), Is.True);
            Assert.That(result, Is.SameAs(tied[0]), $"trial {trial}");
        }
    }

    [Test]
    public void Find_RemovedTiedAnnotationAsProbe_ReturnsFirstOfTheRemainingTies()
    {
        for (int trial = 0; trial < 200; trial++)
        {
            var annList = new AnnotationList<int>();
            var tied = new List<Annotation<int>>();
            for (int i = 0; i < 12; i++)
            {
                var ann = new Annotation<int>(Range<int>.Create(5, 6), FeatureStruct.New().Value);
                annList.Add(ann, false);
                tied.Add(ann);
            }

            Annotation<int> removed = tied[6];
            Assert.That(removed.Remove(false), Is.True);
            Assert.That(annList.Find(removed, out Annotation<int> result), Is.True);
            Assert.That(result, Is.SameAs(tied[0]), $"trial {trial}");
        }
    }
}
