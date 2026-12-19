namespace MediaBeaver.Server.Services.Organise;

/// <summary>
/// Repairs MP3 files whose audio TagLib# can't find, so their tags can be written. Players skip whatever is before
/// the audio and hunt for it; TagLib# trusts what it reads there and gives up when it's wrong. Two cases seen:
/// a second ID3 tag with a broken header (claiming to be bigger than the whole file), and junk (zeros, leftover
/// data) before the audio. The repair cuts the file down to start at its first real audio frame, dropping
/// everything before it, which is only tags and junk.
/// </summary>
public static class Mp3Repair
{
    /// <summary>How far into the file to look for the audio. Junk before it is usually far less.</summary>
    private const int SearchLimit = 8 * 1024 * 1024;

    /// <summary>Frames in a row that must follow each other for a match to count as audio, not chance bytes.</summary>
    private const int FramesInARow = 4;

    /// <summary>
    /// Cuts the file down to start at its first real audio frame, if anything is before it.
    /// </summary>
    /// <returns>True if the file was changed; false if no audio frames were found, or they're already at the start.</returns>
    public static bool TrimToFirstFrame(string path)
    {
        long start;
        using (var stream = System.IO.File.OpenRead(path))
        {
            var buffer = new byte[(int)Math.Min(stream.Length, SearchLimit)];
            stream.ReadExactly(buffer);
            start = FindFirstFrame(buffer);
        }
        if (start <= 0) return false;

        var trimmed = path + ".trimmed";
        try
        {
            using (var source = System.IO.File.OpenRead(path))
            using (var target = System.IO.File.Create(trimmed))
            {
                source.Position = start;
                source.CopyTo(target);
            }
            System.IO.File.Move(trimmed, path, overwrite: true);
        }
        finally
        {
            System.IO.File.Delete(trimmed);
        }
        return true;
    }

    /// <summary>
    /// Where the first MPEG audio frame starts: the first frame header followed by <see cref="FramesInARow"/>
    /// frames in a row, each where the one before says it ends. -1 if there's none.
    /// </summary>
    public static long FindFirstFrame(ReadOnlySpan<byte> data)
    {
        for (var i = 0; i + 4 <= data.Length; i++)
        {
            if (data[i] != 0xFF || (data[i + 1] & 0xE0) != 0xE0) continue;
            var position = i;
            var count = 0;
            while (count < FramesInARow && FrameLength(data, position) is { } length)
            {
                count++;
                position += length;
            }
            // Frames running to the end of what was read count too, for a very short file.
            if (count == FramesInARow || (count > 0 && position >= data.Length)) return i;
        }
        return -1;
    }

    // Layer III bitrates in kbit/s by index, for MPEG-1, and for MPEG-2 and 2.5.
    private static readonly int[] Mpeg1Bitrates = [0, 32, 40, 48, 56, 64, 80, 96, 112, 128, 160, 192, 224, 256, 320];
    private static readonly int[] Mpeg2Bitrates = [0, 8, 16, 24, 32, 40, 48, 56, 64, 80, 96, 112, 128, 144, 160];

    /// <summary>The length of the Layer III frame whose header is at <paramref name="position"/>, or null if there isn't one there.</summary>
    private static int? FrameLength(ReadOnlySpan<byte> data, int position)
    {
        if (position + 4 > data.Length) return null;
        if (data[position] != 0xFF || (data[position + 1] & 0xE0) != 0xE0) return null;
        var version = (data[position + 1] >> 3) & 3; // 0: MPEG-2.5, 2: MPEG-2, 3: MPEG-1 (1 is reserved)
        var layer = (data[position + 1] >> 1) & 3; // 1: Layer III
        var bitrateIndex = data[position + 2] >> 4;
        var sampleRateIndex = (data[position + 2] >> 2) & 3;
        var padding = (data[position + 2] >> 1) & 1;
        if (version == 1 || layer != 1 || bitrateIndex is 0 or 15 || sampleRateIndex == 3) return null;

        int[] mpeg1Rates = [44100, 48000, 32000];
        var sampleRate = mpeg1Rates[sampleRateIndex] >> (version switch { 3 => 0, 2 => 1, _ => 2 });
        return version == 3
            ? 144000 * Mpeg1Bitrates[bitrateIndex] / sampleRate + padding
            : 72000 * Mpeg2Bitrates[bitrateIndex] / sampleRate + padding;
    }
}
