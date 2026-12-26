using Shell.Core;
using Shell.Core.Models;
using Xunit;

namespace Shell.Tests;

public sealed class KMeansTests
{
    [Fact]
    public void Cluster_IsDeterministic_WithFixedSeed()
    {
        Rgb[] pixels = BuildMixedPixels();

        var first = KMeans.Cluster(pixels);
        var second = KMeans.Cluster(pixels);

        Assert.Equal(first.Count, second.Count);
        for (int i = 0; i < first.Count; i++)
        {
            Assert.Equal(first[i].Center, second[i].Center);
            Assert.Equal(first[i].Count, second[i].Count);
        }
    }

    [Fact]
    public void Cluster_RecoversFiveWellSeparatedColors()
    {
        var expected = new[]
        {
            new Rgb(220, 30, 40),
            new Rgb(30, 200, 60),
            new Rgb(40, 80, 230),
            new Rgb(240, 210, 30),
            new Rgb(150, 40, 190)
        };

        Rgb[] pixels = expected.SelectMany(c => Enumerable.Repeat(c, 120)).ToArray();
        var clusters = KMeans.Cluster(pixels, k: 5);

        Assert.Equal(5, clusters.Count);
        Assert.Equal(pixels.Length, clusters.Sum(c => c.Count));
        foreach (Rgb color in expected)
        {
            Assert.Contains(clusters, c => Distance(c.Center, color) <= 6);
        }
    }

    [Fact]
    public void Cluster_SelectsMostVividColorAsAccent()
    {
        var vivid = new Rgb(240, 20, 30);
        var dull = new Rgb(120, 124, 128);
        Rgb[] pixels = Enumerable.Repeat(dull, 900).Concat(Enumerable.Repeat(vivid, 100)).ToArray();

        var clusters = KMeans.Cluster(pixels, k: 5);
        Rgb accent = clusters
            .OrderByDescending(c => ColorMath.Vividness(c.Center))
            .ThenByDescending(c => c.Count)
            .First()
            .Center;

        Assert.True(ColorMath.Vividness(accent) > 0.7, $"Expected vivid accent, got {accent.ToHex()}");
        Assert.True(Distance(accent, vivid) <= 12);
    }

    [Fact]
    public void Cluster_HandlesEmptyAndSmallInputs()
    {
        Assert.Empty(KMeans.Cluster(Array.Empty<Rgb>()));

        var single = new[] { new Rgb(12, 34, 56) };
        var clusters = KMeans.Cluster(single, k: 5);
        Assert.Single(clusters);
        Assert.Equal(single[0], clusters[0].Center);
        Assert.Equal(1, clusters[0].Count);
    }

    private static Rgb[] BuildMixedPixels()
    {
        var rng = new Random(7);
        var centers = new[]
        {
            new Rgb(200, 40, 40), new Rgb(40, 180, 90), new Rgb(50, 90, 210),
            new Rgb(230, 190, 40), new Rgb(120, 60, 160)
        };

        return Enumerable.Range(0, 1000)
            .Select(_ =>
            {
                Rgb baseColor = centers[rng.Next(centers.Length)];
                return new Rgb(
                    (byte)Math.Clamp(baseColor.R + rng.Next(-10, 11), 0, 255),
                    (byte)Math.Clamp(baseColor.G + rng.Next(-10, 11), 0, 255),
                    (byte)Math.Clamp(baseColor.B + rng.Next(-10, 11), 0, 255));
            })
            .ToArray();
    }

    private static int Distance(Rgb a, Rgb b) =>
        Math.Abs(a.R - b.R) + Math.Abs(a.G - b.G) + Math.Abs(a.B - b.B);
}
