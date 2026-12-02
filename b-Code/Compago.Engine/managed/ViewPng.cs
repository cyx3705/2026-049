using System.Buffers.Binary;
using System.IO.Compression;

namespace Compago;

internal sealed class ViewRaster
{
    private const int SamplesPerAxis = 2;
    private readonly int width;
    private readonly int height;
    private readonly byte[] buffer;

    internal ViewRaster(int width, int height)
    {
        this.width = width;
        this.height = height;
        buffer = new byte[width * height * SamplesPerAxis * SamplesPerAxis];
        Array.Fill(buffer, (byte)252);
    }

    internal static int TextWidth(string text, int pixelSize) => text.Length * 6 * pixelSize;

    internal void Label(string label, int left, int top, int pixelSize = 2)
    {
        var size = pixelSize * SamplesPerAxis;
        for (var letter = 0; letter < label.Length; letter++)
        {
            var rows = Glyph(label[letter]);
            for (var row = 0; row < rows.Length; row++)
                for (var col = 0; col < 5; col++)
                    if ((rows[row] & (16 >> col)) != 0)
                        for (var y = 0; y < size; y++)
                            for (var x = 0; x < size; x++)
                                Put(left * SamplesPerAxis + 6 * size * letter + col * size + x,
                                    top * SamplesPerAxis + row * size + y, 72);
        }
    }

    internal void Axis(int originX, int originY, RenderViews.Axis axis)
    {
        var endX = originX + axis.Dx;
        var endY = originY + axis.Dy;
        var length = Math.Sqrt(axis.Dx * axis.Dx + axis.Dy * axis.Dy);
        var unitX = axis.Dx / length;
        var unitY = axis.Dy / length;
        const byte ink = 76;
        var tipX = endX + 8 * unitX;
        var tipY = endY + 8 * unitY;
        Stroke(originX, originY, tipX, tipY, ink);
        Stroke(endX - 3 * unitY, endY + 3 * unitX, endX + 3 * unitY, endY - 3 * unitX, ink);
        ArrowHead(tipX, tipY, unitX, unitY, ink);
        var labelX = axis.Dx == 0 ? tipX + 10 : tipX + 10 * unitX;
        var labelY = axis.Dx == 0 ? tipY : tipY + 10 * unitY;
        Label(axis.Name.ToString(), (int)Math.Round(labelX) - 5, (int)Math.Round(labelY) - 7);
    }

    internal void Stroke(double x0, double y0, double x1, double y1, byte ink) => Line(x0, y0, x1, y1, false, 0, ink);

    internal void Dimension(double x0, double y0, double x1, double y1, byte ink)
    {
        Stroke(x0, y0, x1, y1, ink);
        var dx = x1 - x0;
        var dy = y1 - y0;
        var length = Math.Sqrt(dx * dx + dy * dy);
        if (length < 12) return;
        ArrowHead(x0, y0, -dx / length, -dy / length, ink);
        ArrowHead(x1, y1, dx / length, dy / length, ink);
    }

    private void ArrowHead(double x, double y, double dx, double dy, byte ink)
    {
        Stroke(x, y, x - 5 * dx - 3 * dy, y - 5 * dy + 3 * dx, ink);
        Stroke(x, y, x - 5 * dx + 3 * dy, y - 5 * dy - 3 * dx, ink);
    }

    // Continuous dash phase along the polyline, including tessellated curves.
    internal double Line(double x0, double y0, double x1, double y1, bool hidden, double phase, byte visibleInk = 24)
    {
        var dx = x1 - x0;
        var dy = y1 - y0;
        var length = Math.Sqrt(dx * dx + dy * dy);
        if (length < 1e-8) return phase;
        var steps = Math.Max(1, (int)Math.Ceiling(length * SamplesPerAxis * 2));
        for (var step = 0; step <= steps; step++)
        {
            var t = step / (double)steps;
            if (hidden && (phase + t * length) % 9 >= 5) continue;
            var x = (int)Math.Round((x0 + t * dx) * SamplesPerAxis);
            var y = (int)Math.Round((y0 + t * dy) * SamplesPerAxis);
            byte ink = hidden ? (byte)132 : visibleInk;
            Put(x, y, ink);
            Put(x - 1, y, ink);
            Put(x + 1, y, ink);
            Put(x, y - 1, ink);
            Put(x, y + 1, ink);
        }
        return (phase + length) % 9;
    }

    internal byte[] Pixels()
    {
        const int samples = SamplesPerAxis;
        var stride = width * samples;
        var result = new byte[width * height];
        for (var y = 0; y < height; y++)
            for (var x = 0; x < width; x++)
            {
                var index = y * samples * stride + x * samples;
                result[y * width + x] = (byte)((buffer[index] + buffer[index + 1] +
                    buffer[index + stride] + buffer[index + stride + 1]) / 4);
            }
        return result;
    }

    private void Put(int x, int y, byte shade)
    {
        var stride = width * SamplesPerAxis;
        if ((uint)x >= (uint)stride || (uint)y >= (uint)(height * SamplesPerAxis)) return;
        var index = y * stride + x;
        buffer[index] = Math.Min(buffer[index], shade);
    }

    private static ReadOnlySpan<byte> Glyph(char c) => c switch
    {
        'F' => [31, 16, 16, 30, 16, 16, 16],
        'R' => [30, 17, 17, 30, 20, 18, 17],
        'O' => [14, 17, 17, 17, 17, 17, 14],
        'N' => [17, 25, 25, 21, 19, 19, 17],
        'T' => [31, 4, 4, 4, 4, 4, 4],
        'I' => [31, 4, 4, 4, 4, 4, 31],
        'G' => [14, 17, 16, 23, 17, 17, 15],
        'H' => [17, 17, 17, 31, 17, 17, 17],
        'P' => [30, 17, 17, 30, 16, 16, 16],
        'S' => [15, 16, 16, 14, 1, 1, 30],
        'X' => [17, 17, 10, 4, 10, 17, 17],
        'Y' => [17, 17, 10, 4, 4, 4, 4],
        'Z' => [31, 1, 2, 4, 8, 16, 31],
        'M' => [17, 27, 21, 21, 17, 17, 17],
        'm' => [0, 0, 26, 21, 21, 21, 21],
        'E' => [31, 16, 16, 30, 16, 16, 31],
        'C' => [14, 17, 16, 16, 16, 17, 14],
        'K' => [17, 18, 20, 24, 20, 18, 17],
        '0' => [14, 17, 19, 21, 25, 17, 14],
        '1' => [4, 12, 4, 4, 4, 4, 14],
        '2' => [14, 17, 1, 6, 8, 16, 31],
        '3' => [30, 1, 1, 14, 1, 1, 30],
        '4' => [2, 6, 10, 18, 31, 2, 2],
        '5' => [31, 16, 16, 30, 1, 1, 30],
        '6' => [6, 8, 16, 30, 17, 17, 14],
        '7' => [31, 1, 2, 4, 8, 8, 8],
        '8' => [14, 17, 17, 14, 17, 17, 14],
        '9' => [14, 17, 17, 15, 1, 2, 12],
        '-' => [0, 0, 0, 14, 0, 0, 0],
        '+' => [0, 4, 4, 31, 4, 4, 0],
        '.' => [0, 0, 0, 0, 0, 4, 4],
        '=' => [0, 0, 31, 0, 31, 0, 0],
        '(' => [2, 4, 8, 8, 8, 4, 2],
        ')' => [8, 4, 2, 2, 2, 4, 8],
        _ => [],
    };
}

internal static class ViewPng
{
    internal static void Write(string path, int width, int height, byte[] pixels)
    {
        // PNG grayscale, 8 bits per sample, with one unfiltered scanline per row.
        using var file = new FileStream(path, FileMode.CreateNew, FileAccess.Write);
        file.Write([137, 80, 78, 71, 13, 10, 26, 10]);
        Span<byte> header = stackalloc byte[13];
        header.Clear();
        BinaryPrimitives.WriteInt32BigEndian(header, width);
        BinaryPrimitives.WriteInt32BigEndian(header[4..], height);
        header[8] = 8;
        WriteChunk(file, "IHDR"u8, header);
        using var compressed = new MemoryStream();
        using (var encoder = new ZLibStream(compressed, CompressionLevel.Optimal, leaveOpen: true))
            for (var y = 0; y < height; y++)
            {
                encoder.WriteByte(0);
                encoder.Write(pixels.AsSpan(y * width, width));
            }
        WriteChunk(file, "IDAT"u8, compressed.GetBuffer().AsSpan(0, (int)compressed.Length));
        WriteChunk(file, "IEND"u8, []);
    }

    private static void WriteChunk(Stream stream, ReadOnlySpan<byte> type, ReadOnlySpan<byte> data)
    {
        Span<byte> bytes = stackalloc byte[4];
        BinaryPrimitives.WriteInt32BigEndian(bytes, data.Length);
        stream.Write(bytes);
        stream.Write(type);
        stream.Write(data);
        var crc = UpdateCrc(UpdateCrc(uint.MaxValue, type), data) ^ uint.MaxValue;
        BinaryPrimitives.WriteUInt32BigEndian(bytes, crc);
        stream.Write(bytes);
    }

    private static uint UpdateCrc(uint crc, ReadOnlySpan<byte> bytes)
    {
        foreach (var value in bytes)
        {
            crc ^= value;
            for (var bit = 0; bit < 8; bit++)
                crc = (crc >> 1) ^ ((crc & 1) == 0 ? 0 : 0xedb88320U);
        }
        return crc;
    }
}
