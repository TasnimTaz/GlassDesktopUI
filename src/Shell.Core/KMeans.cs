using Shell.Core.Models;

namespace Shell.Core;

public readonly record struct ColorCluster(Rgb Center, int Count);

/// <summary>
/// Deterministic k-means in RGB space with seeded k-means++ initialization.
/// </summary>
public static class KMeans
{
    public const int DefaultClusters = 5;
    public const int DefaultSeed = 1337;
    private const int DefaultIterations = 50;

    public static IReadOnlyList<ColorCluster> Cluster(
        ReadOnlySpan<Rgb> pixels,
        int k = DefaultClusters,
        int seed = DefaultSeed,
        int maxIterations = DefaultIterations)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(k);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(maxIterations);

        if (pixels.IsEmpty)
        {
            return Array.Empty<ColorCluster>();
        }

        k = Math.Min(k, pixels.Length);
        var rng = new Random(seed);
        var centroids = new double[k][];
        var minDistances = new double[pixels.Length];
        Array.Fill(minDistances, double.PositiveInfinity);

        centroids[0] = ToVector(pixels[rng.Next(pixels.Length)]);

        for (int c = 1; c < k; c++)
        {
            double total = 0.0;
            for (int i = 0; i < pixels.Length; i++)
            {
                double d = DistanceSquared(pixels[i], centroids[c - 1]);
                if (d < minDistances[i])
                {
                    minDistances[i] = d;
                }

                total += minDistances[i];
            }

            int chosen;
            if (total <= 0.0)
            {
                chosen = rng.Next(pixels.Length);
            }
            else
            {
                double target = rng.NextDouble() * total;
                double cumulative = 0.0;
                chosen = pixels.Length - 1;
                for (int i = 0; i < pixels.Length; i++)
                {
                    cumulative += minDistances[i];
                    if (cumulative >= target)
                    {
                        chosen = i;
                        break;
                    }
                }
            }

            centroids[c] = ToVector(pixels[chosen]);
        }

        var counts = new int[k];
        var sums = new double[k][];
        for (int c = 0; c < k; c++)
        {
            sums[c] = new double[3];
        }

        for (int iteration = 0; iteration < maxIterations; iteration++)
        {
            Array.Clear(counts);
            for (int c = 0; c < k; c++)
            {
                Array.Clear(sums[c]);
            }

            Array.Fill(minDistances, double.PositiveInfinity);

            for (int i = 0; i < pixels.Length; i++)
            {
                int nearest = NearestCentroid(pixels[i], centroids, out double distance);
                minDistances[i] = distance;
                counts[nearest]++;
                Rgb p = pixels[i];
                sums[nearest][0] += p.R;
                sums[nearest][1] += p.G;
                sums[nearest][2] += p.B;
            }

            bool changed = false;

            for (int c = 0; c < k; c++)
            {
                if (counts[c] == 0)
                {
                    int farthest = ArgMax(minDistances);
                    centroids[c] = ToVector(pixels[farthest]);
                    changed = true;
                    continue;
                }

                var mean = new[]
                {
                    sums[c][0] / counts[c],
                    sums[c][1] / counts[c],
                    sums[c][2] / counts[c]
                };

                if (Math.Abs(mean[0] - centroids[c][0]) > 0.01
                    || Math.Abs(mean[1] - centroids[c][1]) > 0.01
                    || Math.Abs(mean[2] - centroids[c][2]) > 0.01)
                {
                    changed = true;
                }

                centroids[c] = mean;
            }

            if (!changed)
            {
                break;
            }
        }

        // Final assignment so counts match the returned centers.
        Array.Clear(counts);
        for (int i = 0; i < pixels.Length; i++)
        {
            counts[NearestCentroid(pixels[i], centroids, out _)]++;
        }

        var clusters = new ColorCluster[k];
        for (int c = 0; c < k; c++)
        {
            clusters[c] = new ColorCluster(FromVector(centroids[c]), counts[c]);
        }

        Array.Sort(clusters, static (a, b) =>
        {
            int byCount = b.Count.CompareTo(a.Count);
            return byCount != 0 ? byCount : ColorMath.RelativeLuminance(a.Center).CompareTo(ColorMath.RelativeLuminance(b.Center));
        });

        return clusters;
    }

    private static double[] ToVector(Rgb color) => new[] { (double)color.R, color.G, color.B };

    private static Rgb FromVector(double[] vector) => new(
        (byte)Math.Clamp(Math.Round(vector[0]), 0, 255),
        (byte)Math.Clamp(Math.Round(vector[1]), 0, 255),
        (byte)Math.Clamp(Math.Round(vector[2]), 0, 255));

    private static double DistanceSquared(Rgb pixel, double[] centroid)
    {
        double dr = pixel.R - centroid[0];
        double dg = pixel.G - centroid[1];
        double db = pixel.B - centroid[2];
        return (dr * dr) + (dg * dg) + (db * db);
    }

    private static int NearestCentroid(Rgb pixel, double[][] centroids, out double distance)
    {
        int best = 0;
        distance = DistanceSquared(pixel, centroids[0]);
        for (int c = 1; c < centroids.Length; c++)
        {
            double candidate = DistanceSquared(pixel, centroids[c]);
            if (candidate < distance)
            {
                distance = candidate;
                best = c;
            }
        }

        return best;
    }

    private static int ArgMax(double[] values)
    {
        int best = 0;
        for (int i = 1; i < values.Length; i++)
        {
            if (values[i] > values[best])
            {
                best = i;
            }
        }

        return best;
    }
}
