using TakiOneWUI.Shared.Constants;

namespace TakiOneWUI.Shared.Context;

public interface ISessionContext
{
    int? NegocioId { get; }
    string? NombreNegocio { get; }
    int? SucursalId { get; }
    string? NombreSucursal { get; }
    int? CajaId { get; }
    string? NombreCaja { get; }
    int? UsuarioId { get; }
    string? NombreUsuario { get; }
    string? RolCodigo { get; }
    bool EsAdministradorPrincipal { get; }

    string TecladoVirtualModo { get; }
    bool MostrarPadNumericoPos { get; }
    bool MostrarCuadriculaRapidaPos { get; }
    byte ColumnasCuadriculaPos { get; }
    bool PermitirAperturaCajonSinVenta { get; }
    string ModoRedondeoPrecio { get; }

    bool EstaAutenticado { get; }
    bool EsAdministrador { get; }
    bool DebeMostrarNumPadPos { get; }
    bool DebeMostrarTecladoQwerty { get; }

    event EventHandler? SessionChanged;

    void SetTerminalContext(
        int negocioId,
        string nombreNegocio,
        int sucursalId,
        string nombreSucursal,
        int cajaId,
        string nombreCaja);

    void SetTouchLayoutConfig(
        string tecladoVirtualModo,
        bool mostrarPadNumericoPos,
        bool mostrarCuadriculaRapidaPos,
        byte columnasCuadriculaPos);

    void SetNegocioPoliticas(bool permitirAperturaCajonSinVenta, string? modoRedondeoPrecio = null);

    void SetModoRedondeoPrecio(string modoRedondeoPrecio);

    void SetUsuario(
        int usuarioId,
        string nombreUsuario,
        string rolCodigo,
        bool esAdministradorPrincipal);

    void ClearUsuario();

    void ClearAll();
}

public sealed class SessionContext : ISessionContext
{
    private readonly object _lock = new();

    public int? NegocioId { get; private set; }
    public string? NombreNegocio { get; private set; }
    public int? SucursalId { get; private set; }
    public string? NombreSucursal { get; private set; }
    public int? CajaId { get; private set; }
    public string? NombreCaja { get; private set; }
    public int? UsuarioId { get; private set; }
    public string? NombreUsuario { get; private set; }
    public string? RolCodigo { get; private set; }
    public bool EsAdministradorPrincipal { get; private set; }

    public string TecladoVirtualModo { get; private set; } = EstadosConstants.TecladoVirtual.Completo;
    public bool MostrarPadNumericoPos { get; private set; } = true;
    public bool MostrarCuadriculaRapidaPos { get; private set; } = true;
    public byte ColumnasCuadriculaPos { get; private set; } = 4;
    public bool PermitirAperturaCajonSinVenta { get; private set; } = true;
    public string ModoRedondeoPrecio { get; private set; } = EstadosConstants.ModoRedondeoPrecio.SinRedondeo;

    public bool EstaAutenticado => UsuarioId.HasValue && !string.IsNullOrWhiteSpace(RolCodigo);
    public bool EsAdministrador => string.Equals(RolCodigo, RolesConstants.Admin, StringComparison.OrdinalIgnoreCase);

    public bool DebeMostrarNumPadPos =>
        MostrarPadNumericoPos &&
        !string.Equals(TecladoVirtualModo, EstadosConstants.TecladoVirtual.Desactivado, StringComparison.OrdinalIgnoreCase);

    public bool DebeMostrarTecladoQwerty =>
        string.Equals(TecladoVirtualModo, EstadosConstants.TecladoVirtual.Completo, StringComparison.OrdinalIgnoreCase);

    public event EventHandler? SessionChanged;

    public void SetTerminalContext(
        int negocioId,
        string nombreNegocio,
        int sucursalId,
        string nombreSucursal,
        int cajaId,
        string nombreCaja)
    {
        lock (_lock)
        {
            NegocioId = negocioId;
            NombreNegocio = nombreNegocio;
            SucursalId = sucursalId;
            NombreSucursal = nombreSucursal;
            CajaId = cajaId;
            NombreCaja = nombreCaja;
        }

        SessionChanged?.Invoke(this, EventArgs.Empty);
    }

    public void SetTouchLayoutConfig(
        string tecladoVirtualModo,
        bool mostrarPadNumericoPos,
        bool mostrarCuadriculaRapidaPos,
        byte columnasCuadriculaPos)
    {
        var normalized = tecladoVirtualModo?.Trim().ToUpperInvariant() switch
        {
            EstadosConstants.TecladoVirtual.SoloNumerico => EstadosConstants.TecladoVirtual.SoloNumerico,
            EstadosConstants.TecladoVirtual.Desactivado => EstadosConstants.TecladoVirtual.Desactivado,
            _ => EstadosConstants.TecladoVirtual.Completo
        };

        var cols = (byte)Math.Clamp(columnasCuadriculaPos, (byte)3, (byte)10);

        lock (_lock)
        {
            TecladoVirtualModo = normalized;
            MostrarPadNumericoPos = mostrarPadNumericoPos;
            MostrarCuadriculaRapidaPos = mostrarCuadriculaRapidaPos;
            ColumnasCuadriculaPos = cols;
        }

        SessionChanged?.Invoke(this, EventArgs.Empty);
    }

    public void SetNegocioPoliticas(bool permitirAperturaCajonSinVenta, string? modoRedondeoPrecio = null)
    {
        lock (_lock)
        {
            PermitirAperturaCajonSinVenta = permitirAperturaCajonSinVenta;
            if (!string.IsNullOrWhiteSpace(modoRedondeoPrecio))
                ModoRedondeoPrecio = NormalizarModoRedondeo(modoRedondeoPrecio);
        }

        SessionChanged?.Invoke(this, EventArgs.Empty);
    }

    public void SetModoRedondeoPrecio(string modoRedondeoPrecio)
    {
        lock (_lock)
        {
            ModoRedondeoPrecio = NormalizarModoRedondeo(modoRedondeoPrecio);
        }

        SessionChanged?.Invoke(this, EventArgs.Empty);
    }

    private static string NormalizarModoRedondeo(string? modo) =>
        modo?.Trim() switch
        {
            EstadosConstants.ModoRedondeoPrecio.RedondeoEntero30 => EstadosConstants.ModoRedondeoPrecio.RedondeoEntero30,
            EstadosConstants.ModoRedondeoPrecio.RedondeoMedio50 => EstadosConstants.ModoRedondeoPrecio.RedondeoMedio50,
            _ => EstadosConstants.ModoRedondeoPrecio.SinRedondeo
        };

    public void SetUsuario(
        int usuarioId,
        string nombreUsuario,
        string rolCodigo,
        bool esAdministradorPrincipal)
    {
        lock (_lock)
        {
            UsuarioId = usuarioId;
            NombreUsuario = nombreUsuario;
            RolCodigo = rolCodigo;
            EsAdministradorPrincipal = esAdministradorPrincipal;
        }

        SessionChanged?.Invoke(this, EventArgs.Empty);
    }

    public void ClearUsuario()
    {
        lock (_lock)
        {
            UsuarioId = null;
            NombreUsuario = null;
            RolCodigo = null;
            EsAdministradorPrincipal = false;
        }

        SessionChanged?.Invoke(this, EventArgs.Empty);
    }

    public void ClearAll()
    {
        lock (_lock)
        {
            NegocioId = null;
            NombreNegocio = null;
            SucursalId = null;
            NombreSucursal = null;
            CajaId = null;
            NombreCaja = null;
            UsuarioId = null;
            NombreUsuario = null;
            RolCodigo = null;
            EsAdministradorPrincipal = false;
            TecladoVirtualModo = EstadosConstants.TecladoVirtual.Completo;
            MostrarPadNumericoPos = true;
            MostrarCuadriculaRapidaPos = true;
            ColumnasCuadriculaPos = 4;
            PermitirAperturaCajonSinVenta = true;
            ModoRedondeoPrecio = EstadosConstants.ModoRedondeoPrecio.SinRedondeo;
        }

        SessionChanged?.Invoke(this, EventArgs.Empty);
    }
}
