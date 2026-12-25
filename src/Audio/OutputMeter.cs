using System;
using System.Runtime.InteropServices;

internal static partial class Stereo
{
    // Windows returns one peak value per endpoint. No audio streams or microphone.
    [ComImport, Guid("C02216F6-8C67-4B5B-9D00-D008E73E0064"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface MeterInfo { void GetPeakValue(out float peak); }

    internal sealed class OutputMeter : IDisposable
    {
        readonly string device;
        object? meter;
        object? volume;
        public string Device => device;

        public OutputMeter(string address)
        {
            device = address;
            string endpointId = Find(address) ?? throw new InvalidOperationException("Стереовыход недоступен.");
            var manager = (Enumerator)Activator.CreateInstance(Type.GetTypeFromCLSID(
                new Guid("BCDE0395-E52F-467C-8E3D-C4579291692E"))!)!;
            Endpoint? endpoint = null;
            try
            {
                manager.GetDevice(endpointId, out endpoint);
                var iid = typeof(MeterInfo).GUID;
                endpoint.Activate(ref iid, 23, IntPtr.Zero, out meter);
                iid = typeof(Volume).GUID;
                endpoint.Activate(ref iid, 23, IntPtr.Zero, out volume);
            }
            catch
            {
                Dispose();
                throw;
            }
            finally
            {
                if (endpoint != null) Marshal.ReleaseComObject(endpoint);
                Marshal.ReleaseComObject(manager);
            }
        }

        public float Peak()
        {
            ((MeterInfo)meter!).GetPeakValue(out float value);
            return float.IsFinite(value) ? Math.Clamp(value, 0f, 1f) : 0f;
        }

        public (int Percent, bool Muted) Settings()
        {
            ((Volume)volume!).GetMasterVolumeLevelScalar(out float level);
            ((Volume)volume!).GetMute(out bool muted);
            return ((int)Math.Round(level*100),muted);
        }

        public void Dispose()
        {
            if (volume != null) Marshal.ReleaseComObject(volume);
            if (meter != null) Marshal.ReleaseComObject(meter);
            volume = meter = null;
        }
    }
}
