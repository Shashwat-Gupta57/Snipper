using System.Runtime.InteropServices;
using Vortice.Direct3D;
using Vortice.Direct3D11;
using Vortice.DXGI;
using Windows.Graphics.DirectX.Direct3D11;
using WinRT;

namespace Snipper.Core;

/// <summary>
/// The one GPU device. Creating it loads the graphics driver, which takes about 0.15 s, and holding it costs about 60 MB.
/// So it is kept for a while after a capture, when another is likely, and then let go.
/// </summary>
static class SharedDevice
{
    static readonly TimeSpan Keep = TimeSpan.FromSeconds(30);
    static readonly object gate = new();
    static readonly Timer idle = new(_ => ReleaseIfUnused());
    static (ID3D11Device Device, IDirect3DDevice WinRT)? current;
    static int users;

    /// <summary>Must be paired with <see cref="Return"/>.</summary>
    public static (ID3D11Device Device, IDirect3DDevice WinRT) Rent()
    {
        lock (gate)
        {
            // After a driver update or reset the old device is useless. Its remaining users fail on their own.
            if (current is { } c && c.Device.DeviceRemovedReason.Failure) current = null;
            current ??= Create();
            users++;
            idle.Change(Timeout.InfiniteTimeSpan, Timeout.InfiniteTimeSpan);
            return current.Value;
        }
    }

    public static void Return()
    {
        lock (gate)
            if (--users == 0) idle.Change(Keep, Timeout.InfiniteTimeSpan);
    }

    static void ReleaseIfUnused()
    {
        lock (gate)
        {
            if (users > 0 || current is not { } c) return;
            current = null;
            c.WinRT.Dispose();
            c.Device.Dispose();
        }
        // Windows' capture objects hold on to the device until they are collected.
        GC.Collect();
        GC.WaitForPendingFinalizers();
        GC.Collect();
    }

    static (ID3D11Device, IDirect3DDevice) Create()
    {
        D3D11.D3D11CreateDevice(null, DriverType.Hardware,
            DeviceCreationFlags.BgraSupport | DeviceCreationFlags.VideoSupport, [], out var device).CheckError();
        // The capture, pacing and encoder threads all share this device.
        using (var mt = device!.QueryInterface<ID3D11Multithread>()) mt.SetMultithreadProtected(true);
        using var dxgi = device.QueryInterface<IDXGIDevice>();
        Marshal.ThrowExceptionForHR(CreateDirect3D11DeviceFromDXGIDevice(dxgi.NativePointer, out var abi));
        try { return (device, MarshalInterface<IDirect3DDevice>.FromAbi(abi)); }
        finally { Marshal.Release(abi); }
    }

    public static IDirect3DSurface ToSurface(ID3D11Texture2D texture)
    {
        using var dxgi = texture.QueryInterface<IDXGISurface>();
        Marshal.ThrowExceptionForHR(CreateDirect3D11SurfaceFromDXGISurface(dxgi.NativePointer, out var abi));
        try { return MarshalInterface<IDirect3DSurface>.FromAbi(abi); }
        finally { Marshal.Release(abi); }
    }

    [DllImport("d3d11")] static extern int CreateDirect3D11SurfaceFromDXGISurface(nint dxgiSurface, out nint surface);
    [DllImport("d3d11")] static extern int CreateDirect3D11DeviceFromDXGIDevice(nint dxgiDevice, out nint device);
}
