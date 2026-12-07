using TakiOneWUI.Modules.Sales.DTOs;
using TakiOneWUI.Modules.Sales.PurchasesReturns;
using TakiOneWUI.Shared.Context;
using TakiOneWUI.Shared.Results;

namespace TakiOneWUI.Presentation.ViewModels.PurchasesReturns;

public sealed class ReturnsViewModel : ViewModelBase
{
    private readonly DevolucionService _devolucionService;
    private readonly ISessionContext _session;

    private string _tipoDevolucion = "CLIENTE_VENTA";
    private string _documentoIdTexto = string.Empty;
    private string _codigoProducto = string.Empty;
    private string _cantidadTexto = "1";
    private string _montoUnitarioTexto = "0";
    private bool _reingresaInventario = true;
    private bool _afectaCaja = true;
    private string _motivo = string.Empty;

    public ReturnsViewModel(
        DevolucionService devolucionService,
        ISessionContext session)
    {
        _devolucionService = devolucionService;
        _session = session;
    }

    public string TipoDevolucion
    {
        get => _tipoDevolucion;
        set => SetProperty(ref _tipoDevolucion, value);
    }

    public string DocumentoIdTexto
    {
        get => _documentoIdTexto;
        set => SetProperty(ref _documentoIdTexto, value);
    }

    public string CodigoProducto
    {
        get => _codigoProducto;
        set => SetProperty(ref _codigoProducto, value);
    }

    public string CantidadTexto
    {
        get => _cantidadTexto;
        set => SetProperty(ref _cantidadTexto, value);
    }

    public string MontoUnitarioTexto
    {
        get => _montoUnitarioTexto;
        set => SetProperty(ref _montoUnitarioTexto, value);
    }

    public bool ReingresaInventario
    {
        get => _reingresaInventario;
        set => SetProperty(ref _reingresaInventario, value);
    }

    public bool AfectaCaja
    {
        get => _afectaCaja;
        set => SetProperty(ref _afectaCaja, value);
    }

    public string Motivo
    {
        get => _motivo;
        set => SetProperty(ref _motivo, value);
    }

    public void LimpiarFormulario()
    {
        TipoDevolucion = "CLIENTE_VENTA";
        DocumentoIdTexto = string.Empty;
        CodigoProducto = string.Empty;
        CantidadTexto = "1";
        MontoUnitarioTexto = "0";
        ReingresaInventario = true;
        AfectaCaja = true;
        Motivo = string.Empty;
    }

    public Task<Result<IReadOnlyList<DevolucionDto>>> ListarDevolucionesAsync(DateTime? desdeUtc = null, DateTime? hastaUtc = null) =>
        _devolucionService.ListarAsync(_session.SucursalId ?? 0, desdeUtc, hastaUtc);

    public async Task<Result<DevolucionDto>> RegistrarDevolucionAsync(
        string tipo,
        long documentoId,
        string codigoProducto,
        decimal cantidad,
        decimal montoUnitario,
        bool reingresa,
        bool afectaCaja,
        string motivo)
    {
        var res = await _devolucionService.RegistrarDevolucionAsync(new RegistrarDevolucionRequestDto(
            _session.SucursalId ?? 0,
            _session.UsuarioId ?? 0,
            tipo,
            new[] { new ItemDevolucionRequestDto(codigoProducto, cantidad, montoUnitario, reingresa) },
            motivo,
            VentaId: tipo == "CLIENTE_VENTA" ? documentoId : null,
            PedidoClienteId: tipo == "CLIENTE_PEDIDO" ? documentoId : null,
            CompraId: tipo == "PROVEEDOR" ? documentoId : null,
            CajaId: afectaCaja ? _session.CajaId : null,
            AfectaCajaEfectivo: afectaCaja)).ConfigureAwait(false);

        if (res.IsSuccess)
            LimpiarFormulario();

        return res;
    }
}
