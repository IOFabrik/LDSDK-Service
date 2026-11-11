using System.Security.Cryptography;
using System.Text;
using LDSDK.Core;
using Xunit;

namespace LDSDK.Core.Tests;

public sealed class SourceCaptureTests
{
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void RejectsGrowthWithoutReadingOrCopyingPastObservedLength(bool copy)
    {
        // Length remains the value sampled before the writer appended. A read
        // through EOF would consume every byte supplied by this growing stream.
        using var source = new SampledLengthStream("original-and-appended", 8);
        using var output = new MemoryStream();
        var error = Assert.Throws<GenerationFailure>(() =>
            SourceCapture.ReadPass(source, 8, copy ? output : null));
        Assert.Equal("sourceChanged", error.Code);
        Assert.InRange(source.BytesRead, 0, 9);
        Assert.InRange(output.Length, 0, 8);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void RejectsEarlyEofWithoutAcceptingPartialSource(bool copy)
    {
        using var source = new SampledLengthStream("short", 20);
        using var output = new MemoryStream();
        var error = Assert.Throws<GenerationFailure>(() =>
            SourceCapture.ReadPass(source, 20, copy ? output : null));
        Assert.Equal("sourceChanged", error.Code);
        Assert.InRange(output.Length, 0, 5);
    }

    [Fact]
    public void RejectsLengthChangeBeforeStartingAnotherPass()
    {
        using var source = new SampledLengthStream("changed-length", 14);
        var error = Assert.Throws<GenerationFailure>(() => SourceCapture.ReadPass(source, 8));
        Assert.Equal("sourceChanged", error.Code);
        Assert.Equal(0, source.BytesRead);
    }

    [Fact]
    public void HashesCompleteStablePass()
    {
        using var source = new SampledLengthStream("original", 8);
        var digest = SourceCapture.ReadPass(source, 8);
        Assert.Equal(8, digest.SizeBytes);
        Assert.Equal(Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes("original"))), digest.Sha256);
    }

    private sealed class SampledLengthStream(string contents, long sampledLength) : Stream
    {
        private readonly MemoryStream bytes = new(Encoding.UTF8.GetBytes(contents));
        public int BytesRead { get; private set; }
        public override long Length => sampledLength;
        public override bool CanRead => true;
        public override bool CanSeek => true;
        public override bool CanWrite => false;
        public override long Position { get => bytes.Position; set => bytes.Position = value; }
        public override int Read(byte[] buffer, int offset, int count)
        {
            var read = bytes.Read(buffer, offset, count);
            BytesRead += read;
            return read;
        }
        public override int Read(Span<byte> buffer)
        {
            var read = bytes.Read(buffer);
            BytesRead += read;
            return read;
        }
        public override int ReadByte()
        {
            var value = bytes.ReadByte();
            if (value != -1) BytesRead++;
            return value;
        }
        public override long Seek(long offset, SeekOrigin origin) => bytes.Seek(offset, origin);
        public override void Flush() { }
        public override void SetLength(long value) => throw new NotSupportedException();
        public override void Write(byte[] buffer, int offset, int count) => throw new NotSupportedException();
        protected override void Dispose(bool disposing)
        {
            if (disposing) bytes.Dispose();
            base.Dispose(disposing);
        }
    }
}
