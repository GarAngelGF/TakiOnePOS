using Microsoft.EntityFrameworkCore;

namespace TakiOne.MpGateway.Api.Data;

public sealed class MpGatewayDbContext : DbContext
{
    public MpGatewayDbContext(DbContextOptions<MpGatewayDbContext> options) : base(options) { }

    public DbSet<CoreNegocio> Negocios => Set<CoreNegocio>();
    public DbSet<CoreSucursal> Sucursales => Set<CoreSucursal>();
    public DbSet<CoreCaja> Cajas => Set<CoreCaja>();
    public DbSet<CoreUsuario> Usuarios => Set<CoreUsuario>();

    public DbSet<MpOAuthSesion> OAuthSesiones => Set<MpOAuthSesion>();
    public DbSet<MpCuentaVinculada> CuentasVinculadas => Set<MpCuentaVinculada>();
    public DbSet<MpSucursal> SucursalesMp => Set<MpSucursal>();
    public DbSet<MpCajaPos> CajasPosMp => Set<MpCajaPos>();
    public DbSet<MpTerminalPoint> TerminalesPoint => Set<MpTerminalPoint>();
    public DbSet<MpIntencionPago> IntencionesPago => Set<MpIntencionPago>();
    public DbSet<MpAuditoriaEvento> AuditoriaEventos => Set<MpAuditoriaEvento>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<CoreNegocio>(e =>
        {
            e.ToTable("Negocios", "core");
            e.HasKey(x => x.NegocioId);
        });

        modelBuilder.Entity<CoreSucursal>(e =>
        {
            e.ToTable("Sucursales", "core");
            e.HasKey(x => x.SucursalId);
        });

        modelBuilder.Entity<CoreCaja>(e =>
        {
            e.ToTable("Cajas", "core");
            e.HasKey(x => x.CajaId);
        });

        modelBuilder.Entity<CoreUsuario>(e =>
        {
            e.ToTable("Usuarios", "core");
            e.HasKey(x => x.UsuarioId);
        });

        modelBuilder.Entity<MpOAuthSesion>(e =>
        {
            e.ToTable("OAuthSesiones", "mp");
            e.HasKey(x => x.StateToken);
            e.HasIndex(x => x.SessionId).IsUnique();
            e.Property(x => x.StateToken).HasMaxLength(64).IsUnicode(false).IsFixedLength();
            e.Property(x => x.RedirectUri).HasMaxLength(500);
            e.Property(x => x.AlgoritmoCifrado).HasMaxLength(30).IsUnicode(false);
            e.Property(x => x.KeyVersion).HasMaxLength(40).IsUnicode(false);
            e.Property(x => x.EquipoOrigen).HasMaxLength(100);
            e.Property(x => x.CodigoError).HasMaxLength(60).IsUnicode(false);
            e.Property(x => x.MensajeError).HasMaxLength(300);
            e.Property(x => x.Estado).HasMaxLength(15).IsUnicode(false);
        });

        modelBuilder.Entity<MpCuentaVinculada>(e =>
        {
            e.ToTable("CuentasVinculadas", "mp");
            e.HasKey(x => x.MpUserId);
            e.Property(x => x.MpUserId).ValueGeneratedNever();
            e.Property(x => x.CorreoCuentaMp).HasMaxLength(150);
            e.Property(x => x.NombreTitularMp).HasMaxLength(150);
            e.Property(x => x.SiteId).HasMaxLength(10).IsUnicode(false);
            e.Property(x => x.PublicKey).HasMaxLength(120).IsUnicode(false);
            e.Property(x => x.AlgoritmoCifrado).HasMaxLength(30).IsUnicode(false);
            e.Property(x => x.KeyVersion).HasMaxLength(40).IsUnicode(false);
            e.Property(x => x.ScopeAutorizado).HasMaxLength(250);
            e.Property(x => x.EstadoVinculacion).HasMaxLength(30).IsUnicode(false);
            e.Property(x => x.UltimoErrorRefresh).HasMaxLength(300);
        });

        modelBuilder.Entity<MpSucursal>(e =>
        {
            e.ToTable("SucursalesMp", "mp");
            e.HasKey(x => x.StoreIdMp);
            e.Property(x => x.StoreIdMp).HasMaxLength(64).IsUnicode(false);
            e.Property(x => x.ExternalStoreId).HasMaxLength(64).IsUnicode(false);
            e.Property(x => x.NombreStoreMp).HasMaxLength(120);
        });

        modelBuilder.Entity<MpCajaPos>(e =>
        {
            e.ToTable("CajasPosMp", "mp");
            e.HasKey(x => x.PosIdMp);
            e.Property(x => x.PosIdMp).HasMaxLength(64).IsUnicode(false);
            e.Property(x => x.StoreIdMp).HasMaxLength(64).IsUnicode(false);
            e.Property(x => x.ExternalPosId).HasMaxLength(64).IsUnicode(false);
            e.Property(x => x.NombrePosMp).HasMaxLength(120);
            e.Property(x => x.QrData).HasMaxLength(500);
            e.Property(x => x.QrImageUrl).HasMaxLength(500);
        });

        modelBuilder.Entity<MpTerminalPoint>(e =>
        {
            e.ToTable("TerminalesPoint", "mp");
            e.HasKey(x => x.DeviceId);
            e.Property(x => x.DeviceId).HasMaxLength(100).IsUnicode(false);
            e.Property(x => x.AliasTerminal).HasMaxLength(80);
            e.Property(x => x.ModoOperacion).HasMaxLength(15).IsUnicode(false);
            e.Property(x => x.StoreIdMp).HasMaxLength(64).IsUnicode(false);
            e.Property(x => x.PosIdMp).HasMaxLength(64).IsUnicode(false);
            e.Property(x => x.ExternalId).HasMaxLength(64).IsUnicode(false);
            e.Property(x => x.NumeroSerie).HasMaxLength(80).IsUnicode(false);
            e.Property(x => x.ModeloDispositivo).HasMaxLength(60).IsUnicode(false);
            e.Property(x => x.EstadoOnboarding).HasMaxLength(25).IsUnicode(false);
        });

        modelBuilder.Entity<MpIntencionPago>(e =>
        {
            e.ToTable("IntencionesPago", "mp");
            e.HasKey(x => x.IntencionPagoId);
            e.Property(x => x.DeviceId).HasMaxLength(100).IsUnicode(false);
            e.Property(x => x.OrigenTipo).HasMaxLength(15).IsUnicode(false);
            e.Property(x => x.MpPaymentIntentId).HasMaxLength(80).IsUnicode(false);
            e.Property(x => x.MpOrderId).HasMaxLength(80).IsUnicode(false);
            e.Property(x => x.MpOrderPaymentId).HasMaxLength(80).IsUnicode(false);
            e.Property(x => x.ApiVersion).HasMaxLength(20).IsUnicode(false);
            e.Property(x => x.Monto).HasColumnType("decimal(12, 2)");
            e.Property(x => x.Estado).HasMaxLength(20).IsUnicode(false);
            e.Property(x => x.TipoTarjeta).HasMaxLength(20).IsUnicode(false);
            e.Property(x => x.Ultimos4Digitos).HasMaxLength(4).IsUnicode(false).IsFixedLength();
            e.Property(x => x.CodigoError).HasMaxLength(60).IsUnicode(false);
            e.Property(x => x.MensajeError).HasMaxLength(400);
        });

        modelBuilder.Entity<MpAuditoriaEvento>(e =>
        {
            e.ToTable("AuditoriaEventos", "mp");
            e.HasKey(x => x.AuditoriaEventoId);
            e.Property(x => x.DeviceId).HasMaxLength(100).IsUnicode(false);
            e.Property(x => x.TipoEvento).HasMaxLength(40).IsUnicode(false);
            e.Property(x => x.Resultado).HasMaxLength(15).IsUnicode(false);
            e.Property(x => x.CodigoError).HasMaxLength(60).IsUnicode(false);
            e.Property(x => x.DetalleJson).HasMaxLength(1000);
            e.Property(x => x.EquipoOIp).HasMaxLength(100);
        });
    }
}
