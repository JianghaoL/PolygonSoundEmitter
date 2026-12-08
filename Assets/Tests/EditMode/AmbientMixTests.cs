using NUnit.Framework;

public class AmbientMixTests
{
    const float Eps = 1e-4f;
    const float MinDist = 0.5f;

    static float[] Gains(params float[] distances)
    {
        var gains = new float[distances.Length];
        AmbientMix.ComputeEnergyGains(distances, distances.Length, gains, MinDist);
        return gains;
    }

    [Test]
    public void SingleSource_FullGain()
        => Assert.That(Gains(5f)[0], Is.EqualTo(1f).Within(Eps));

    [Test]
    public void TwoEqualDistances_EachMinus3dB()
    {
        var g = Gains(3f, 3f);
        Assert.That(g[0], Is.EqualTo(0.70710678f).Within(Eps));
        Assert.That(g[1], Is.EqualTo(0.70710678f).Within(Eps));
    }

    [Test]
    public void SecondTwiceAsFar_GetsOneFifthOfThePower()
    {
        // w = 1, 0.25 → power shares 0.8 / 0.2
        var g = Gains(1f, 2f);
        Assert.That(g[0], Is.EqualTo(0.8944272f).Within(Eps));
        Assert.That(g[1], Is.EqualTo(0.4472136f).Within(Eps));
    }

    [TestCase(1f, 2f)]
    [TestCase(0.7f, 9f)]
    [TestCase(4f, 4.1f)]
    [TestCase(30f, 0.6f)]
    public void TotalPower_IsAlwaysOne(float d0, float d1)
    {
        var g = Gains(d0, d1);
        Assert.That(g[0] * g[0] + g[1] * g[1], Is.EqualTo(1f).Within(Eps));
    }

    [Test]
    public void ZeroDistance_IsClamped_NoNaNOrInfinity()
    {
        // 0 is clamped to 0.5, so (0, 1) behaves exactly like (0.5, 1) — same ratio as (1, 2)
        var g = Gains(0f, 1f);
        Assert.That(float.IsNaN(g[0]) || float.IsInfinity(g[0]), Is.False);
        Assert.That(g[0], Is.EqualTo(0.8944272f).Within(Eps));
        Assert.That(g[1], Is.EqualTo(0.4472136f).Within(Eps));
    }

    [Test]
    public void CountSmallerThanArray_OnlyWritesCount()
    {
        var distances = new[] { 2f, 999f };
        var gains = new[] { -1f, -1f };
        AmbientMix.ComputeEnergyGains(distances, 1, gains, MinDist);
        Assert.That(gains[0], Is.EqualTo(1f).Within(Eps));
        Assert.That(gains[1], Is.EqualTo(-1f), "entry beyond count must be untouched");
    }

    [Test]
    public void ZeroCount_DoesNothing()
    {
        var gains = new[] { -1f };
        Assert.DoesNotThrow(() => AmbientMix.ComputeEnergyGains(new float[1], 0, gains, MinDist));
        Assert.That(gains[0], Is.EqualTo(-1f));
    }

    // ---------- Step 6d: TransitionBlend ----------

    [TestCase(-5f, 0f)]
    [TestCase(-2f, 0f)]
    [TestCase(-1f, 0.15625f)]
    [TestCase(0f, 0.5f)]
    [TestCase(1f, 0.84375f)]
    [TestCase(2f, 1f)]
    [TestCase(10f, 1f)]
    public void Blend_SymmetricBand(float signedDistance, float expected)
        => Assert.That(AmbientMix.TransitionBlend(signedDistance, 2f, 2f), Is.EqualTo(expected).Within(Eps));

    [Test]
    public void Blend_IsMonotonic()
    {
        var previous = -1f;
        for (var s = -3f; s <= 3f; s += 0.05f)
        {
            var b = AmbientMix.TransitionBlend(s, 2f, 2f);
            Assert.That(b, Is.GreaterThanOrEqualTo(previous), $"dropped at s = {s}");
            previous = b;
        }
    }

    [TestCase(-1f, 0f)]
    [TestCase(0f, 0f)]
    [TestCase(2f, 0.5f)]
    public void Blend_OutsideOnlyBand(float signedDistance, float expected)
        => Assert.That(AmbientMix.TransitionBlend(signedDistance, 0f, 4f), Is.EqualTo(expected).Within(Eps));

    [TestCase(-0.1f, 0f)]
    [TestCase(0f, 0f)]
    [TestCase(0.1f, 1f)]
    public void Blend_ZeroWidths_HardSwitch_NoNaN(float signedDistance, float expected)
        => Assert.That(AmbientMix.TransitionBlend(signedDistance, 0f, 0f), Is.EqualTo(expected));
}
