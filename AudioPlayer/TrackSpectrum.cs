using NAudio.Dsp;
using NAudio.Wave;
using System.Threading.Channels;

namespace AudioPlayer;

// Read only the playing file. At most one position is queued, even while scrubbing.
// The UI draws the last completed spectrum and never waits on the decoder or FFT.
internal sealed class TrackSpectrum : IDisposable
{
    internal const int Bands = 48;
    const int Bits = 11;
    const int Size = 1 << Bits;
    readonly float[] levels = new float[Bands];
    readonly Channel<double> positions = Channel.CreateBounded<double>(new BoundedChannelOptions(1)
    {
        SingleReader = true, SingleWriter = true, FullMode = BoundedChannelFullMode.DropOldest
    });
    volatile bool closed;
    volatile bool unavailable;
    public bool Unavailable => unavailable;

    public TrackSpectrum(string file) => _ = Task.Run(() => Analyze(file));

    public void Sample(double seconds, Span<float> destination)
    {
        positions.Writer.TryWrite(seconds);
        lock (levels) levels.CopyTo(destination);
    }

    async Task Analyze(string file)
    {
        try
        {
            using var reader = new MediaFoundationReader(file);
            var source = reader.ToSampleProvider();
            int rate = source.WaveFormat.SampleRate, channels = source.WaveFormat.Channels;
            var samples = new float[Size * channels];
            var fft = new Complex[Size];
            var window = new float[Size];
            var result = new float[Bands];
            var edges = BandEdges(rate);
            for (int i = 0; i < Size; i++) window[i] = (float)FastFourierTransform.HannWindow(i, Size);

            // Reuse overlapping windows and seek only on a jump. Position is in PCM frames.
            long next = -1;
            await foreach (double seconds in positions.Reader.ReadAllAsync())
            {
                if (closed) break;
                long start = Math.Max(0, (long)(seconds * rate) - Size / 2);
                if (next < 0 || start < next - Size || start > next + rate / 4)
                {
                    reader.CurrentTime = TimeSpan.FromSeconds((double)start / rate);
                    next = start;
                }
                while (next < start)
                {
                    int skip = (int)Math.Min(Size, start - next);
                    int n = source.Read(samples, 0, skip * channels);
                    if (n < channels) { next = start; break; }
                    next += n / channels;
                }
                int keep = (int)(next - start) * channels;
                if (keep > 0) Array.Copy(samples, samples.Length - keep, samples, 0, keep);
                int filled = keep;
                while (filled < samples.Length)
                {
                    int n = source.Read(samples, filled, samples.Length - filled);
                    if (n == 0) break;
                    filled += n;
                }
                Array.Clear(samples, filled, samples.Length - filled);
                next = start + Size;
                for (int i = 0; i < Size; i++)
                {
                    float sample = 0;
                    for (int ch = 0; ch < channels; ch++) sample += samples[i * channels + ch];
                    fft[i].X = sample * window[i] / channels;
                    fft[i].Y = 0;
                }
                FastFourierTransform.FFT(true, Bits, fft);
                for (int i = 0; i < Bands; i++)
                {
                    float energy = 0;
                    for (int bin = edges[i]; bin < edges[i + 1]; bin++)
                        energy += fft[bin].X * fft[bin].X + fft[bin].Y * fft[bin].Y;
                    result[i] = Math.Clamp((10 * MathF.Log10(energy + 1e-10f) + 78 + i * .18f) / 66, 0, 1);
                }
                lock (levels) result.CopyTo(levels, 0);
            }
        }
        catch (Exception) { unavailable = true; } // Playback may support formats the analysis reader cannot decode.
    }

    // A logarithmic split alone gives several bass bands no bins at 44.1/48 kHz.
    // Allocate at least one real FFT bin per band, then space the rest logarithmically.
    static int[] BandEdges(int rate)
    {
        var edges = new int[Bands + 1];
        edges[0] = 1; // Skip DC.
        int end = Math.Clamp((int)Math.Round(16000d * Size / rate), Bands + 1, Size / 2);
        for (int i = 1; i < Bands; i++)
        {
            double ratio = Math.Pow((double)end / edges[i - 1], 1d / (Bands + 1 - i));
            edges[i] = Math.Max(edges[i - 1] + 1, (int)Math.Round(edges[i - 1] * ratio));
        }
        edges[Bands] = end;
        return edges;
    }

    public void Dispose()
    {
        closed = true;
        positions.Writer.TryComplete();
    }
}
