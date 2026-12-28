using System;
using System.IO;
using System.Runtime.InteropServices;

namespace FreefallWin
{
    internal sealed class AudioRecorder : IDisposable
    {
        private const uint WaveMapper = 0xffffffff;
        private const uint WaveFormatPcm = 1;
        private const uint MaximumRecordingBytes = 16000 * 2 * 120;
        private IntPtr waveHandle;
        private IntPtr headerPointer;
        private IntPtr audioBuffer;
        private bool headerPrepared;

        public bool IsRecording { get; private set; }

        public void Start()
        {
            if (IsRecording)
            {
                throw new InvalidOperationException("A voice recording is already in progress.");
            }

            var format = new WaveFormatEx
            {
                FormatTag = (ushort)WaveFormatPcm,
                Channels = 1,
                SamplesPerSecond = 16000,
                BitsPerSample = 16,
                BlockAlign = 2,
                AverageBytesPerSecond = 32000,
                ExtraSize = 0
            };

            var result = waveInOpen(out waveHandle, WaveMapper, ref format, IntPtr.Zero, IntPtr.Zero, 0);
            EnsureNoWaveError(result, "open the microphone");

            try
            {
                audioBuffer = Marshal.AllocHGlobal((int)MaximumRecordingBytes);
                headerPointer = Marshal.AllocHGlobal(Marshal.SizeOf(typeof(WaveHeader)));
                var header = new WaveHeader
                {
                    Data = audioBuffer,
                    BufferLength = MaximumRecordingBytes,
                    BytesRecorded = 0
                };
                Marshal.StructureToPtr(header, headerPointer, false);

                result = waveInPrepareHeader(waveHandle, headerPointer, (uint)Marshal.SizeOf(typeof(WaveHeader)));
                EnsureNoWaveError(result, "prepare microphone recording");
                headerPrepared = true;

                result = waveInAddBuffer(waveHandle, headerPointer, (uint)Marshal.SizeOf(typeof(WaveHeader)));
                EnsureNoWaveError(result, "start microphone recording");
                result = waveInStart(waveHandle);
                EnsureNoWaveError(result, "start microphone recording");
                IsRecording = true;
            }
            catch
            {
                ReleaseResources();
                throw;
            }
        }

        public byte[] Stop()
        {
            if (!IsRecording || waveHandle == IntPtr.Zero)
            {
                throw new InvalidOperationException("There is no active voice recording.");
            }

            try
            {
                EnsureNoWaveError(waveInStop(waveHandle), "stop microphone recording");
                EnsureNoWaveError(waveInReset(waveHandle), "finish microphone recording");
                var header = (WaveHeader)Marshal.PtrToStructure(headerPointer, typeof(WaveHeader));
                var recordedLength = Math.Min(header.BytesRecorded, MaximumRecordingBytes);
                if (recordedLength < 3200)
                {
                    throw new InvalidOperationException("The recording was too short. Record a phrase and try again.");
                }

                var pcm = new byte[recordedLength];
                Marshal.Copy(audioBuffer, pcm, 0, (int)recordedLength);
                return BuildWaveFile(pcm);
            }
            finally
            {
                IsRecording = false;
                ReleaseResources();
            }
        }

        public void Dispose()
        {
            if (waveHandle != IntPtr.Zero)
            {
                IsRecording = false;
                waveInStop(waveHandle);
                waveInReset(waveHandle);
                ReleaseResources();
            }
        }

        private static byte[] BuildWaveFile(byte[] pcm)
        {
            using (var stream = new MemoryStream())
            using (var writer = new BinaryWriter(stream))
            {
                writer.Write(new[] { (byte)'R', (byte)'I', (byte)'F', (byte)'F' });
                writer.Write(pcm.Length + 36);
                writer.Write(new[] { (byte)'W', (byte)'A', (byte)'V', (byte)'E' });
                writer.Write(new[] { (byte)'f', (byte)'m', (byte)'t', (byte)' ' });
                writer.Write(16);
                writer.Write((ushort)WaveFormatPcm);
                writer.Write((ushort)1);
                writer.Write(16000);
                writer.Write(32000);
                writer.Write((ushort)2);
                writer.Write((ushort)16);
                writer.Write(new[] { (byte)'d', (byte)'a', (byte)'t', (byte)'a' });
                writer.Write(pcm.Length);
                writer.Write(pcm);
                writer.Flush();
                return stream.ToArray();
            }
        }

        private void ReleaseResources()
        {
            if (waveHandle != IntPtr.Zero)
            {
                waveInReset(waveHandle);
                if (headerPrepared && headerPointer != IntPtr.Zero)
                {
                    waveInUnprepareHeader(waveHandle, headerPointer, (uint)Marshal.SizeOf(typeof(WaveHeader)));
                    headerPrepared = false;
                }

                waveInClose(waveHandle);
                waveHandle = IntPtr.Zero;
            }

            if (headerPointer != IntPtr.Zero)
            {
                Marshal.FreeHGlobal(headerPointer);
                headerPointer = IntPtr.Zero;
            }

            if (audioBuffer != IntPtr.Zero)
            {
                Marshal.FreeHGlobal(audioBuffer);
                audioBuffer = IntPtr.Zero;
            }
        }

        private static void EnsureNoWaveError(uint result, string operation)
        {
            if (result != 0)
            {
                throw new InvalidOperationException(
                    "Windows could not " + operation + " (multimedia error " + result + "). Check microphone access.");
            }
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct WaveFormatEx
        {
            public ushort FormatTag;
            public ushort Channels;
            public uint SamplesPerSecond;
            public uint AverageBytesPerSecond;
            public ushort BlockAlign;
            public ushort BitsPerSample;
            public ushort ExtraSize;
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct WaveHeader
        {
            public IntPtr Data;
            public uint BufferLength;
            public uint BytesRecorded;
            public UIntPtr User;
            public uint Flags;
            public uint Loops;
            public IntPtr Next;
            public UIntPtr Reserved;
        }

        [DllImport("winmm.dll", SetLastError = true)]
        private static extern uint waveInOpen(
            out IntPtr handle,
            uint deviceId,
            ref WaveFormatEx format,
            IntPtr callback,
            IntPtr instance,
            uint flags);

        [DllImport("winmm.dll", SetLastError = true)]
        private static extern uint waveInPrepareHeader(IntPtr handle, IntPtr header, uint size);

        [DllImport("winmm.dll", SetLastError = true)]
        private static extern uint waveInAddBuffer(IntPtr handle, IntPtr header, uint size);

        [DllImport("winmm.dll", SetLastError = true)]
        private static extern uint waveInStart(IntPtr handle);

        [DllImport("winmm.dll", SetLastError = true)]
        private static extern uint waveInStop(IntPtr handle);

        [DllImport("winmm.dll", SetLastError = true)]
        private static extern uint waveInReset(IntPtr handle);

        [DllImport("winmm.dll", SetLastError = true)]
        private static extern uint waveInUnprepareHeader(IntPtr handle, IntPtr header, uint size);

        [DllImport("winmm.dll", SetLastError = true)]
        private static extern uint waveInClose(IntPtr handle);
    }
}
