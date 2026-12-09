using NUnit.Framework;
using SIL.Machine.Annotations;
using SIL.Machine.DataStructures;
using SIL.Machine.FeatureModel;

namespace SIL.Machine.FiniteState;

[TestFixture]
public class FstTests : PhoneticTestsBase
{
    private PhoneticFstOperations _operations = default!;

    public override void FixtureSetUp()
    {
        base.FixtureSetUp();
        _operations = new PhoneticFstOperations(Characters);
    }

    [Test]
    public void IsDeterminizable()
    {
        var featSys = new FeatureSystem
        {
            new StringFeature("A"),
            new StringFeature("B"),
            new StringFeature("C"),
            new StringFeature("D"),
            new StringFeature("E"),
            new StringFeature("F"),
        };

        var fst = new Fst<AnnotatedStringData, int>(_operations);
        fst.StartState = fst.CreateState();
        State<AnnotatedStringData, int> s1 = fst.StartState.Arcs.Add(
            FeatureStruct.New(featSys).Feature("A").EqualTo("true").Value,
            FeatureStruct.New(featSys).Feature("E").EqualTo("true").Value,
            fst.CreateState()
        );
        State<AnnotatedStringData, int> s2 = fst.StartState.Arcs.Add(
            FeatureStruct.New(featSys).Feature("A").EqualTo("true").Value,
            FeatureStruct.New(featSys).Feature("F").EqualTo("true").Value,
            fst.CreateState()
        );
        State<AnnotatedStringData, int> s3 = s1.Arcs.Add(
            FeatureStruct.New(featSys).Feature("B").EqualTo("true").Value,
            FeatureStruct.New(featSys).Feature("D").EqualTo("true").Value,
            fst.CreateState()
        );
        s2.Arcs.Add(
            FeatureStruct.New(featSys).Feature("C").EqualTo("true").Value,
            FeatureStruct.New(featSys).Feature("D").EqualTo("true").Value,
            s3
        );
        State<AnnotatedStringData, int> s4 = s3.Arcs.Add(
            FeatureStruct.New(featSys).Feature("A").EqualTo("true").Value,
            FeatureStruct.New(featSys).Feature("A").EqualTo("true").Value,
            fst.CreateAcceptingState()
        );
        Assert.That(fst.IsDeterminizable, Is.True);

        s4.Arcs.Add(
            FeatureStruct.New(featSys).Feature("A").EqualTo("true").Value,
            FeatureStruct.New(featSys).Feature("A").EqualTo("true").Value,
            s4
        );

        Assert.That(fst.IsDeterminizable, Is.False);
    }

    [Test]
    public void Determinize()
    {
        var featSys = new FeatureSystem
        {
            new StringFeature("A"),
            new StringFeature("B"),
            new StringFeature("C"),
            new StringFeature("D"),
            new StringFeature("E"),
            new StringFeature("F"),
        };

        var nfst = new Fst<AnnotatedStringData, int>(_operations);
        nfst.StartState = nfst.CreateState();
        State<AnnotatedStringData, int> s1 = nfst.StartState.Arcs.Add(
            FeatureStruct.New(featSys).Feature("A").EqualTo("true").Value,
            FeatureStruct.New(featSys).Feature("C").EqualTo("true").Value,
            nfst.CreateState()
        );
        State<AnnotatedStringData, int> sa = s1.Arcs.Add(
            FeatureStruct.New(featSys).Feature("D").EqualTo("true").Value,
            FeatureStruct.New(featSys).Feature("E").EqualTo("true").Value,
            nfst.CreateAcceptingState()
        );

        State<AnnotatedStringData, int> s2 = nfst.StartState.Arcs.Add(
            FeatureStruct.New(featSys).Feature("A").EqualTo("true").Value,
            FeatureStruct.New(featSys).Feature("B").EqualTo("true").Value,
            nfst.CreateState()
        );
        State<AnnotatedStringData, int> s3 = s2.Arcs.Add(
            FeatureStruct.New(featSys).Value,
            FeatureStruct.New(featSys).Value,
            nfst.CreateState()
        );
        s3.Arcs.Add(
            FeatureStruct.New(featSys).Feature("B").EqualTo("true").Value,
            FeatureStruct.New(featSys).Feature("B").EqualTo("true").Value,
            sa
        );

        Fst<AnnotatedStringData, int> dfst;
        Assert.That(nfst.TryDeterminize(out dfst), Is.True);
    }

    [Test]
    public void Compose()
    {
        var featSys = new FeatureSystem { new StringFeature("value") };

        var fst1 = new Fst<AnnotatedStringData, int>(_operations);
        fst1.StartState = fst1.CreateState();
        State<AnnotatedStringData, int> s1 = fst1.StartState.Arcs.Add(
            FeatureStruct.New(featSys).Feature("value").EqualTo("a").Value,
            FeatureStruct.New(featSys).Feature("value").EqualTo("x").Value,
            fst1.CreateAcceptingState()
        );
        s1.Arcs.Add(
            FeatureStruct.New(featSys).Feature("value").EqualTo("b").Value,
            FeatureStruct.New(featSys).Feature("value").EqualTo("y").Value,
            s1
        );

        var fst2 = new Fst<AnnotatedStringData, int>(_operations);
        fst2.StartState = fst2.CreateAcceptingState();
        fst2.StartState.Arcs.Add(FeatureStruct.New(featSys).Feature("value").EqualTo("x").Value, null, fst2.StartState);
        fst2.StartState.Arcs.Add(
            FeatureStruct.New(featSys).Feature("value").EqualTo("y").Value,
            FeatureStruct.New(featSys).Feature("value").EqualTo("z").Value,
            fst2.StartState
        );

        Fst<AnnotatedStringData, int> composedFsa = fst1.Compose(fst2);
        var writer = new StringWriter();
        composedFsa.ToGraphViz(writer);
        Assert.That(
            writer.ToString().Replace("\r\n", "\n"),
            Is.EqualTo(
                @"digraph G {
  0 [shape=""diamond"", color=""green""];
  0 -> 1 [label=""[value:\""a\""],1:ε""];
  1 [shape=""circle"", color=""red"", peripheries=""2""];
  1 -> 1 [label=""[value:\""b\""],1:([value:\""z\""],∪)""];
}
".Replace("\r\n", "\n")
            )
        );
    }

    [Test]
    public void Transduce()
    {
        var fst = new Fst<AnnotatedStringData, int>(_operations) { UseUnification = false };
        fst.StartState = fst.CreateAcceptingState();
        fst.StartState.Arcs.Add(FeatureStruct.New(PhoneticFeatSys).Symbol("nas-", "nas?").Value, fst.StartState);
        fst.StartState.Arcs.Add(
            FeatureStruct.New(PhoneticFeatSys).Symbol("nas+").Symbol("cor+", "cor-").Value,
            fst.StartState
        );
        State<AnnotatedStringData, int> s1 = fst.StartState.Arcs.Add(
            FeatureStruct.New(PhoneticFeatSys).Symbol("cor?").Symbol("nas+").Value,
            FeatureStruct.New(PhoneticFeatSys).Symbol("cor-").Value,
            fst.CreateState()
        );
        s1.Arcs.Add(FeatureStruct.New(PhoneticFeatSys).Symbol("cor-").Value, fst.StartState);
        State<AnnotatedStringData, int> s2 = fst.StartState.Arcs.Add(
            FeatureStruct.New(PhoneticFeatSys).Symbol("cor?").Symbol("nas+").Value,
            FeatureStruct.New(PhoneticFeatSys).Symbol("cor+").Value,
            fst.CreateAcceptingState()
        );
        s2.Arcs.Add(
            FeatureStruct.New(PhoneticFeatSys).Symbol("cor?").Symbol("nas+").Value,
            FeatureStruct.New(PhoneticFeatSys).Symbol("cor+").Value,
            s2
        );
        s2.Arcs.Add(
            FeatureStruct.New(PhoneticFeatSys).Symbol("nas-", "nas?").Symbol("cor+", "cor?").Value,
            fst.StartState
        );
        s2.Arcs.Add(FeatureStruct.New(PhoneticFeatSys).Symbol("nas+").Symbol("cor+").Value, fst.StartState);
        s2.Arcs.Add(
            FeatureStruct.New(PhoneticFeatSys).Symbol("cor?").Symbol("nas+").Value,
            FeatureStruct.New(PhoneticFeatSys).Symbol("cor-").Value,
            s1
        );

        Fst<AnnotatedStringData, int> dfst = fst.Determinize();

        AnnotatedStringData data = CreateStringData("caNp");
        FstResult<AnnotatedStringData, int> result;
        Assert.That(dfst.Transduce(data, data.Annotations.First, null, true, true, true, out result), Is.True);
        Assert.That(result.Output.String, Is.EqualTo("camp"));

        data = CreateStringData("caN");
        Assert.That(dfst.Transduce(data, data.Annotations.First, null, true, true, true, out result), Is.True);
        Assert.That(result.Output.String, Is.EqualTo("can"));

        data = CreateStringData("carp");
        Assert.That(dfst.Transduce(data, data.Annotations.First, null, true, true, true, out result), Is.True);
        Assert.That(result.Output.String, Is.EqualTo("carp"));

        fst = new Fst<AnnotatedStringData, int>(_operations) { UseUnification = false };
        fst.StartState = fst.CreateAcceptingState();
        s1 = fst
            .StartState.Arcs.Add(FeatureStruct.New(PhoneticFeatSys).Symbol("cons+").Value, fst.CreateState())
            .Arcs.Add(FeatureStruct.New(PhoneticFeatSys).Symbol("cons-").Value, fst.CreateState());
        s2 = s1.Arcs.Add(FeatureStruct.New(PhoneticFeatSys).Symbol("nas+").Value, null, fst.CreateState());
        State<AnnotatedStringData, int> s3 = s1.Arcs.Add(
            FeatureStruct.New(PhoneticFeatSys).Symbol("voice-").Value,
            fst.CreateState()
        );
        s3.Arcs.Add(null, FeatureStruct.New(PhoneticFeatSys).Symbol(Bdry).Feature("strRep").EqualTo(".").Value, s2);
        s3.Arcs.Add(
                null,
                FeatureStruct.New(PhoneticFeatSys).Symbol(Bdry).Feature("strRep").EqualTo("+").Value,
                fst.CreateState()
            )
            .Arcs.Add(null, FeatureStruct.New(PhoneticFeatSys).Symbol(Bdry).Feature("strRep").EqualTo(".").Value, s2);
        s2.Arcs.Add(FeatureStruct.New(PhoneticFeatSys).Symbol("cons+").Value, fst.CreateAcceptingState());

        dfst = fst.Determinize();

        data = CreateStringData("camp");
        Assert.That(dfst.Transduce(data, data.Annotations.First, null, true, true, true, out result), Is.True);
        Assert.That(result.Output.String, Is.EqualTo("cap"));

        data = CreateStringData("casp");
        IEnumerable<FstResult<AnnotatedStringData, int>> results;
        Assert.That(dfst.Transduce(data, data.Annotations.First, null, true, true, true, out results), Is.True);
        FstResult<AnnotatedStringData, int>[] resultsArray = results.ToArray();
        Assert.That(resultsArray.Length, Is.EqualTo(2));
        Assert.That(resultsArray.Select(r => r.Output.String), Is.EquivalentTo(new[] { "cas+.p", "cas.p" }));
    }

    [Test]
    public void Transduce_DeterministicFstDoesNotLoopOnOptionalIterativeAnnotation()
    {
        var fst = new Fst<AnnotatedStringData, int> { UseUnification = false };
        fst.StartState = fst.CreateAcceptingState();
        State<AnnotatedStringData, int> otherState = fst.CreateState();
        fst.StartState.Arcs.Add(Characters['a'], otherState);
        otherState.Arcs.Add(Characters['a'], fst.StartState);
        Fst<AnnotatedStringData, int> deterministicFst = fst.Determinize();

        AnnotatedStringData data = CreateStringData("aa");
        data.Annotations.First.Optional = true;
        data.Annotations.First.Iterative = true;

        Assert.That(deterministicFst.IsDeterministic, Is.True);
        Assert.That(
            deterministicFst.Transduce(
                data,
                data.Annotations.First,
                null,
                true,
                true,
                true,
                out FstResult<AnnotatedStringData, int> _
            ),
            Is.True
        );
    }

    // The FST needs two a's and the input has one starred a, as its middle or its last annotation.
    [TestCase("ab", true, ExpectedResult = true)]
    [TestCase("ab", false, ExpectedResult = false)]
    [TestCase("a", true, ExpectedResult = true)]
    [TestCase("a", false, ExpectedResult = false)]
    public bool Transduce_RepeatIterativeAnnotations(string input, bool repeat)
    {
        var fst = new Fst<AnnotatedStringData, int> { UseUnification = false, RepeatIterativeAnnotations = repeat };
        fst.StartState = fst.CreateState();
        State<AnnotatedStringData, int> state = fst
            .StartState.Arcs.Add(Characters['a'], fst.CreateState())
            .Arcs.Add(Characters['a'], input.Length == 1 ? fst.CreateAcceptingState() : fst.CreateState());
        if (input.Length > 1)
            state.Arcs.Add(Characters['b'], fst.CreateAcceptingState());

        AnnotatedStringData data = CreateStringData(input);
        data.Annotations.First.Optional = true;
        data.Annotations.First.Iterative = true;

        return fst.Transduce(
            data,
            data.Annotations.First,
            null,
            true,
            true,
            true,
            out FstResult<AnnotatedStringData, int> _
        );
    }

    [Test]
    public void DerivedFstsKeepRepeatIterativeAnnotations()
    {
        var fst = new Fst<AnnotatedStringData, int> { UseUnification = false, RepeatIterativeAnnotations = false };
        fst.StartState = fst.CreateState();
        fst.StartState.Arcs.Add(Characters['a'], fst.CreateAcceptingState());

        Assert.That(fst.Determinize().RepeatIterativeAnnotations, Is.False);
        Assert.That(fst.EpsilonRemoval().RepeatIterativeAnnotations, Is.False);
        Assert.That(fst.GetInputAcceptor().RepeatIterativeAnnotations, Is.False);
        Assert.That(fst.GetOutputAcceptor().RepeatIterativeAnnotations, Is.False);
        Assert.That(fst.Intersect(fst).RepeatIterativeAnnotations, Is.False);
        Assert.That(fst.Compose(fst).RepeatIterativeAnnotations, Is.False);
    }

    [TestCase(true)]
    [TestCase(false)]
    public void ResultCompare(bool leftToRight)
    {
        var fst = new Fst<AnnotatedStringData, int>(_operations) { UseUnification = false };
        fst.StartState = fst.CreateAcceptingState();
        fst = fst.Determinize();
        fst.Direction = leftToRight ? Direction.LeftToRight : Direction.RightToLeft;
        var greedy1 = new FstResult<AnnotatedStringData, int>(
            fst.RegistersEqualityComparer,
            null,
            null,
            new AnnotatedStringData(""),
            null,
            0,
            false,
            new Annotation<int>(Range<int>.Create(1, 2), null),
            [],
            0
        );
        var greedy4 = new FstResult<AnnotatedStringData, int>(
            fst.RegistersEqualityComparer,
            null,
            null,
            new AnnotatedStringData(""),
            null,
            0,
            false,
            new Annotation<int>(Range<int>.Create(4, 5), null),
            [],
            0
        );
        var lazy3 = new FstResult<AnnotatedStringData, int>(
            fst.RegistersEqualityComparer,
            null,
            null,
            new AnnotatedStringData(""),
            null,
            0,
            true,
            new Annotation<int>(Range<int>.Create(3, 4), null),
            [],
            0
        );
        var lazy2 = new FstResult<AnnotatedStringData, int>(
            fst.RegistersEqualityComparer,
            null,
            null,
            new AnnotatedStringData(""),
            null,
            0,
            true,
            new Annotation<int>(Range<int>.Create(2, 3), null),
            [],
            0
        );
        Assert.That(fst.ResultCompare(greedy1, greedy1), Is.Zero);
        Assert.That(fst.ResultCompare(greedy4, greedy4), Is.Zero);
        Assert.That(fst.ResultCompare(lazy2, lazy2), Is.Zero);
        Assert.That(fst.ResultCompare(lazy3, lazy3), Is.Zero);

        Assert.That(fst.ResultCompare(greedy1, greedy4), Is.EqualTo(-fst.ResultCompare(greedy4, greedy1)));
        Assert.That(fst.ResultCompare(greedy1, lazy3), Is.EqualTo(-fst.ResultCompare(lazy3, greedy1)));
        Assert.That(fst.ResultCompare(greedy1, lazy2), Is.EqualTo(-fst.ResultCompare(lazy2, greedy1)));
        Assert.That(fst.ResultCompare(greedy4, lazy3), Is.EqualTo(-fst.ResultCompare(lazy3, greedy4)));
        Assert.That(fst.ResultCompare(greedy4, lazy2), Is.EqualTo(-fst.ResultCompare(lazy2, greedy4)));
        Assert.That(fst.ResultCompare(lazy3, lazy2), Is.EqualTo(-fst.ResultCompare(lazy2, lazy3)));

        Assert.That(fst.ResultCompare(greedy1, lazy3), Is.EqualTo(1));
        Assert.That(fst.ResultCompare(greedy1, lazy2), Is.EqualTo(1));
        Assert.That(fst.ResultCompare(greedy4, lazy3), Is.EqualTo(1));
        Assert.That(fst.ResultCompare(greedy4, lazy2), Is.EqualTo(1));

        // Changing the direction should reverse the result of the comparisons.
        int result = leftToRight ? 1 : -1;
        Assert.That(fst.ResultCompare(greedy1, greedy4), Is.EqualTo(result));
        Assert.That(fst.ResultCompare(lazy3, lazy2), Is.EqualTo(result));

        // Test lazy and greedy that share a common annotation.
        var greedy3 = new FstResult<AnnotatedStringData, int>(
            fst.RegistersEqualityComparer,
            null,
            null,
            new AnnotatedStringData(""),
            null,
            0,
            false,
            new Annotation<int>(Range<int>.Create(3, 4), null),
            [],
            0
        );
        Assert.That(fst.ResultCompare(greedy3, lazy3), Is.EqualTo(1));
    }
}
