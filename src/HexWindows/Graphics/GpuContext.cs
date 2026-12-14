using System.Reflection;
using System.Text;
using Vortice.Direct3D;
using Vortice.Direct3D11;
using Vortice.DirectComposition;
using Vortice.DXGI;
using Vortice.D3DCompiler;

namespace HexWindows.Graphics;

/// <summary>Device Direct3D 11 + DirectComposition condiviso da tutte le animazioni. Nasce alla prima animazione e si libera da fermo.</summary>
internal sealed class GpuContext : IDisposable
{
    public ID3D11Device Device { get; }
    public ID3D11DeviceContext Context { get; }
    public IDXGIFactory2 Factory { get; }
    public IDCompositionDevice CompDevice { get; }
    public ID3D11VertexShader VertexShader { get; }
    public ID3D11SamplerState Sampler { get; }

    private readonly Dictionary<string, ID3D11PixelShader> _pixelShaders = new(StringComparer.OrdinalIgnoreCase);
    private readonly IDXGIDevice _dxgiDevice;

    public GpuContext()
    {
        var levels = new[] { FeatureLevel.Level_11_1, FeatureLevel.Level_11_0 };
        D3D11.D3D11CreateDevice(null, DriverType.Hardware, DeviceCreationFlags.BgraSupport, levels,
            out ID3D11Device? device, out ID3D11DeviceContext? context).CheckError();
        Device = device!;
        Context = context!;

        _dxgiDevice = Device.QueryInterface<IDXGIDevice>();
        using (var adapter = _dxgiDevice.GetAdapter())
            Factory = adapter.GetParent<IDXGIFactory2>();
        CompDevice = DComp.DCompositionCreateDevice<IDCompositionDevice>(_dxgiDevice);

        VertexShader = Device.CreateVertexShader(CompileShader("Glitch", "VSMain", "vs_5_0"));

        Sampler = Device.CreateSamplerState(new SamplerDescription(Filter.MinMagMipLinear,
            TextureAddressMode.Clamp, TextureAddressMode.Clamp, TextureAddressMode.Clamp));
    }

    public ID3D11PixelShader GetPixelShader(string effect)
    {
        if (!_pixelShaders.TryGetValue(effect, out var ps))
        {
            ps = Device.CreatePixelShader(CompileShader(effect, "PSMain", "ps_5_0"));
            _pixelShaders[effect] = ps;
        }
        return ps;
    }

    /// <summary>Bytecode già compilato, per processo: ogni shader si compila una volta sola anche se il device viene ricreato.</summary>
    private static readonly System.Collections.Concurrent.ConcurrentDictionary<string, byte[]> BytecodeCache = new(StringComparer.OrdinalIgnoreCase);

    private static byte[] CompileShader(string effect, string entry, string profile) =>
        BytecodeCache.GetOrAdd($"{effect}|{entry}|{profile}", _ => CompileShaderUncached(effect, entry, profile));

    private static byte[] CompileShaderUncached(string effect, string entry, string profile)
    {
        string resource = $"HexWindows.Graphics.Shaders.{effect}.hlsl";
        using var stream = Assembly.GetExecutingAssembly().GetManifestResourceStream(resource)
            ?? throw new InvalidOperationException($"Shader '{effect}' non trovato ({resource})");
        string source = new StreamReader(stream, Encoding.UTF8).ReadToEnd();

        var hr = Compiler.Compile(source, entry, effect + ".hlsl", profile, out Blob? code, out Blob? errors);
        if (hr.Failure || code == null)
        {
            string msg = errors?.AsString() ?? hr.ToString();
            errors?.Dispose();
            throw new InvalidOperationException($"Compilazione di {effect}.{entry} fallita: {msg}");
        }
        try { return code.AsBytes(); }
        finally { code.Dispose(); errors?.Dispose(); }
    }

    public void Dispose()
    {
        foreach (var ps in _pixelShaders.Values) ps.Dispose();
        Sampler.Dispose();
        VertexShader.Dispose();
        CompDevice.Dispose();
        Factory.Dispose();
        _dxgiDevice.Dispose();
        Context.ClearState();
        Context.Flush();
        Context.Dispose();
        Device.Dispose();
    }
}
