namespace TakiOneWUI.Data.Generated.Entities;

public partial class AuditoriaEventos
{
    public long AuditoriaEventoId { get; set; }

    public Guid CorrelationId { get; set; }

    public int NegocioId { get; set; }

    public int? SucursalId { get; set; }

    public int? UsuarioId { get; set; }

    public long? MpUserId { get; set; }

    public string? DeviceId { get; set; }

    public string TipoEvento { get; set; } = null!;

    public string Resultado { get; set; } = null!;

    public string? CodigoError { get; set; }

    public string? DetalleJson { get; set; }

    public string? EquipoOIp { get; set; }

    public DateTime FechaEventoUtc { get; set; }

    public virtual Negocios Negocio { get; set; } = null!;

    public virtual Sucursales? Sucursal { get; set; }

    public virtual Usuarios? Usuario { get; set; }
}
