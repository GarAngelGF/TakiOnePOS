using TakiOneWUI.Modules.Sales.DTOs;
using TakiOneWUI.Modules.Sales.PurchasesReturns;
using TakiOneWUI.Modules.Suppliers.DTOs;
using TakiOneWUI.Modules.Suppliers.Services;
using TakiOneWUI.Shared.Context;
using TakiOneWUI.Shared.Results;

namespace TakiOneWUI.Presentation.ViewModels.PurchasesReturns;

public sealed class PurchasesViewModel : ViewModelBase
{
    private readonly CompraService _compraService;
    private readonly ProveedorService _proveedorService;
    private readonly ISessionContext _session;

    public PurchasesViewModel(
        CompraService compraService,
        ProveedorService proveedorService,
        ISessionContext session)
    {
        _compraService = compraService;
        _proveedorService = proveedorService;
        _session = session;
    }

    public Task<Result<IReadOnlyList<ProveedorDto>>> ListarProveedoresAsync() =>
        _proveedorService.ListarAsync(_session.NegocioId ?? 0);

    public Task<Result<IReadOnlyList<CompraDto>>> ListarComprasAsync(DateTime? desdeUtc = null, DateTime? hastaUtc = null) =>
        _compraService.ListarAsync(_session.SucursalId ?? 0, desdeUtc, hastaUtc);

    public Task<Result<CompraDto>> RegistrarCompraAsync(
        int proveedorId,
        string codigoProducto,
        decimal cantidad,
        decimal costoUnitario,
        bool pagadaDesdeCaja,
        string? folioDocumento) =>
        _compraService.RegistrarCompraAsync(new RegistrarCompraRequestDto(
            _session.SucursalId ?? 0,
            proveedorId,
            _session.UsuarioId ?? 0,
            new[] { new ItemCompraRequestDto(codigoProducto, cantidad, costoUnitario) },
            OrdenCompraId: null,
            CajaId: pagadaDesdeCaja ? _session.CajaId : null,
            PagadaDesdeCaja: pagadaDesdeCaja,
            FolioDocumento: folioDocumento));
}
