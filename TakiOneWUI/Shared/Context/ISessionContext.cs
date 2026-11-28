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
    long? SesionCajaId { get; }
    int? UsuarioId { get; }
    string? NombreUsuario { get; }
    string? RolCodigo { get; }
    bool EsAdministradorPrincipal { get; }

    bool EstaAutenticado { get; }
    bool EsAdministrador { get; }
    bool TieneSesionCajaAbierta { get; }

    event EventHandler? SessionChanged;

    void SetTerminalContext(
        int negocioId,
        string nombreNegocio,
        int sucursalId,
        string nombreSucursal,
        int cajaId,
        string nombreCaja);

    void SetUsuario(
        int usuarioId,
        string nombreUsuario,
        string rolCodigo,
        bool esAdministradorPrincipal);

    void SetSesionCaja(long? sesionCajaId);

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
    public long? SesionCajaId { get; private set; }
    public int? UsuarioId { get; private set; }
    public string? NombreUsuario { get; private set; }
    public string? RolCodigo { get; private set; }
    public bool EsAdministradorPrincipal { get; private set; }

    public bool EstaAutenticado => UsuarioId.HasValue && !string.IsNullOrWhiteSpace(RolCodigo);
    public bool EsAdministrador => string.Equals(RolCodigo, RolesConstants.Admin, StringComparison.OrdinalIgnoreCase);
    public bool TieneSesionCajaAbierta => SesionCajaId.HasValue;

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

    public void SetSesionCaja(long? sesionCajaId)
    {
        lock (_lock)
        {
            SesionCajaId = sesionCajaId;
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
            SesionCajaId = null;
            UsuarioId = null;
            NombreUsuario = null;
            RolCodigo = null;
            EsAdministradorPrincipal = false;
        }

        SessionChanged?.Invoke(this, EventArgs.Empty);
    }
}
