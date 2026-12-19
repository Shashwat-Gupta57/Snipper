using System.Runtime.InteropServices;
using Vortice.Direct3D11;

namespace Snipper.Core;

/// <summary>
/// Reads the pictures of a video one after the other, decoded on the GPU. Windows offers this only through COM, so its
/// functions are called by their place in each interface.
/// </summary>
sealed unsafe class VideoDecoder : IDisposable
{
    const int Video = unchecked((int)0xFFFFFFFC); // MF_SOURCE_READER_FIRST_VIDEO_STREAM
    const int AllStreams = unchecked((int)0xFFFFFFFE);
    static readonly Guid MajorType = new("48eba18e-f8c9-4687-bf11-0a74c9f96a8f"), SubType = new("f7e34c9a-42e8-4714-b74b-cb29d72c35e5");
    static readonly Guid VideoType = new("73646976-0000-0010-8000-00AA00389B71"), Nv12 = new("3231564E-0000-0010-8000-00AA00389B71");
    static readonly Guid DeviceManager = new("ec822da2-e1e9-4b29-a0d8-563c719f5269"), HardwareTransforms = new("a634a91c-822b-41b9-a494-4de4643612b0");
    static readonly Guid DxgiBuffer = new("e7174cfa-1c9e-48b1-8866-626226bfc258"), Texture2D = new("6f15aaf2-d208-4e89-9ab4-489535d34f9c");

    nint reader, manager;

    public VideoDecoder(string path, ID3D11Device device)
    {
        Check(MFStartup(0x20070, 0));
        nint attributes = 0, type = 0;
        try
        {
            Check(MFCreateDXGIDeviceManager(out uint token, out manager));
            Check(((delegate* unmanaged<nint, nint, uint, int>)Slot(manager, 7))(manager, device.NativePointer, token)); // ResetDevice
            Check(MFCreateAttributes(out attributes, 2));
            fixed (Guid* key = &DeviceManager) Check(((delegate* unmanaged<nint, Guid*, nint, int>)Slot(attributes, 27))(attributes, key, manager)); // SetUnknown
            fixed (Guid* key = &HardwareTransforms) Check(((delegate* unmanaged<nint, Guid*, int, int>)Slot(attributes, 21))(attributes, key, 1)); // SetUINT32
            Check(MFCreateSourceReaderFromURL(path, attributes, out reader));

            var select = (delegate* unmanaged<nint, int, int, int>)Slot(reader, 4); // SetStreamSelection
            Check(select(reader, AllStreams, 0));
            Check(select(reader, Video, 1));
            Check(MFCreateMediaType(out type));
            SetGuid(type, MajorType, VideoType);
            SetGuid(type, SubType, Nv12);
            Check(((delegate* unmanaged<nint, int, nint, nint, int>)Slot(reader, 7))(reader, Video, 0, type)); // SetCurrentMediaType
        }
        catch { Dispose(); throw; }
        finally { Release(ref attributes); Release(ref type); }
    }

    static void SetGuid(nint type, Guid key, Guid value) => Check(((delegate* unmanaged<nint, Guid*, Guid*, int>)Slot(type, 24))(type, &key, &value));

    /// <summary>The next picture read is the last one before <paramref name="time"/> that can be decoded on its own.</summary>
    public void Seek(TimeSpan time)
    {
        var none = Guid.Empty;
        var position = stackalloc long[3]; // PROPVARIANT
        (position[0], position[1], position[2]) = (20 /* VT_I8 */, time.Ticks, 0);
        Check(((delegate* unmanaged<nint, Guid*, long*, int>)Slot(reader, 8))(reader, &none, position));
    }

    /// <summary>Null at the end. The picture must be disposed, or decoding stops once all its textures are taken.</summary>
    public Picture? Next()
    {
        while (true)
        {
            int stream, flags;
            long time;
            nint sample;
            Check(((delegate* unmanaged<nint, int, int, int*, int*, long*, nint*, int>)Slot(reader, 9))(reader, Video, 0, &stream, &flags, &time, &sample)); // ReadSample
            if (sample != 0)
            {
                try { return new(sample, TimeSpan.FromTicks(time)); }
                catch { Release(ref sample); throw; }
            }
            if ((flags & 2) != 0) return null; // end of stream
        }
    }

    public sealed class Picture : IDisposable
    {
        nint sample;
        readonly ID3D11Texture2D texture;
        readonly uint index;
        public TimeSpan Time { get; }

        internal Picture(nint sample, TimeSpan time)
        {
            nint buffer = 0, dxgi = 0;
            try
            {
                Check(((delegate* unmanaged<nint, int, nint*, int>)Slot(sample, 40))(sample, 0, &buffer)); // GetBufferByIndex
                if (Marshal.QueryInterface(buffer, in DxgiBuffer, out dxgi) < 0)
                    throw new InvalidOperationException("This PC's graphics can't decode this video.");
                nint resource;
                uint at;
                fixed (Guid* id = &Texture2D) Check(((delegate* unmanaged<nint, Guid*, nint*, int>)Slot(dxgi, 3))(dxgi, id, &resource)); // GetResource
                Check(((delegate* unmanaged<nint, uint*, int>)Slot(dxgi, 4))(dxgi, &at)); // GetSubresourceIndex
                (texture, index, Time, this.sample) = (new(resource), at, time, sample);
            }
            finally { Release(ref dxgi); Release(ref buffer); }
        }

        /// <summary>Decoders round the size up, so only the part that is picture is copied.</summary>
        public void CopyTo(ID3D11DeviceContext context, ID3D11Texture2D to) =>
            context.CopySubresourceRegion(to, 0, 0, 0, 0, texture, index, new Vortice.Mathematics.Box(0, 0, 0, (int)to.Description.Width, (int)to.Description.Height, 1));

        public void Dispose()
        {
            if (sample == 0) return;
            texture.Dispose();
            Release(ref sample);
        }
    }

    public void Dispose()
    {
        Release(ref reader);
        Release(ref manager);
        MFShutdown();
    }

    static void* Slot(nint o, int place) => (*(void***)o)[place];

    static void Release(ref nint o)
    {
        if (o != 0) Marshal.Release(o);
        o = 0;
    }

    static void Check(int result) => Marshal.ThrowExceptionForHR(result);

    [DllImport("mfplat")] static extern int MFStartup(int version, int flags);
    [DllImport("mfplat")] static extern int MFShutdown();
    [DllImport("mfplat")] static extern int MFCreateAttributes(out nint attributes, int size);
    [DllImport("mfplat")] static extern int MFCreateMediaType(out nint type);
    [DllImport("mfplat")] static extern int MFCreateDXGIDeviceManager(out uint token, out nint manager);
    [DllImport("mfreadwrite", CharSet = CharSet.Unicode)] static extern int MFCreateSourceReaderFromURL(string path, nint attributes, out nint reader);
}
