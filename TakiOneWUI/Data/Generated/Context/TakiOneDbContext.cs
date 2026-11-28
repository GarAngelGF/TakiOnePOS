using Microsoft.EntityFrameworkCore;
using TakiOneWUI.Data.Generated.Entities;
using TakiOneWUI.Data.Generated.Views;

namespace TakiOneWUI.Data.Generated.Context;

// 100% regenerable por Scaffold-DbContext / EF Core Power Tools.
// Nunca editar manualmente; extender únicamente en Data/Partials/TakiOneDbContext.Partial.cs.
public partial class TakiOneDbContext : DbContext
{
    public TakiOneDbContext(DbContextOptions<TakiOneDbContext> options)
        : base(options)
    {
    }

    // [core]
    public virtual DbSet<Roles> Roles { get; set; } = null!;
    public virtual DbSet<Negocios> Negocios { get; set; } = null!;
    public virtual DbSet<Sucursales> Sucursales { get; set; } = null!;
    public virtual DbSet<Cajas> Cajas { get; set; } = null!;
    public virtual DbSet<Usuarios> Usuarios { get; set; } = null!;
    public virtual DbSet<Licencias> Licencias { get; set; } = null!;

    // [inv]
    public virtual DbSet<Departamentos> Departamentos { get; set; } = null!;
    public virtual DbSet<Productos> Productos { get; set; } = null!;
    public virtual DbSet<InventarioSucursal> InventarioSucursal { get; set; } = null!;
    public virtual DbSet<KardexInventario> KardexInventario { get; set; } = null!;

    // [promo]
    public virtual DbSet<Promociones> Promociones { get; set; } = null!;
    public virtual DbSet<PromocionProductosCondicion> PromocionProductosCondicion { get; set; } = null!;
    public virtual DbSet<PromocionProductosBeneficio> PromocionProductosBeneficio { get; set; } = null!;
    public virtual DbSet<HistorialReactivaciones> HistorialReactivaciones { get; set; } = null!;
    public virtual DbSet<HistorialAplicaciones> HistorialAplicaciones { get; set; } = null!;

    // [prov]
    public virtual DbSet<Proveedores> Proveedores { get; set; } = null!;
    public virtual DbSet<OrdenesCompra> OrdenesCompra { get; set; } = null!;
    public virtual DbSet<DetalleOrdenesCompra> DetalleOrdenesCompra { get; set; } = null!;

    // [pos]
    public virtual DbSet<MetodosPago> MetodosPago { get; set; } = null!;
    public virtual DbSet<NaturalezasMovimientoCaja> NaturalezasMovimientoCaja { get; set; } = null!;
    public virtual DbSet<CategoriasMovimientoCaja> CategoriasMovimientoCaja { get; set; } = null!;
    public virtual DbSet<GastosRecurrentes> GastosRecurrentes { get; set; } = null!;
    public virtual DbSet<AccesosRapidosPos> AccesosRapidosPos { get; set; } = null!;
    public virtual DbSet<CortesCaja> CortesCaja { get; set; } = null!;
    public virtual DbSet<AperturasCajon> AperturasCajon { get; set; } = null!;
    public virtual DbSet<MovimientosCaja> MovimientosCaja { get; set; } = null!;
    public virtual DbSet<Compras> Compras { get; set; } = null!;
    public virtual DbSet<DetalleCompras> DetalleCompras { get; set; } = null!;
    public virtual DbSet<Ventas> Ventas { get; set; } = null!;
    public virtual DbSet<DetalleVentas> DetalleVentas { get; set; } = null!;
    public virtual DbSet<PagosVenta> PagosVenta { get; set; } = null!;
    public virtual DbSet<Clientes> Clientes { get; set; } = null!;
    public virtual DbSet<PedidosClientes> PedidosClientes { get; set; } = null!;
    public virtual DbSet<DetallePedidosClientes> DetallePedidosClientes { get; set; } = null!;
    public virtual DbSet<AbonosPedidoCliente> AbonosPedidoCliente { get; set; } = null!;
    public virtual DbSet<Devoluciones> Devoluciones { get; set; } = null!;
    public virtual DbSet<DetalleDevoluciones> DetalleDevoluciones { get; set; } = null!;

    // [mp]
    public virtual DbSet<OAuthSesiones> OAuthSesiones { get; set; } = null!;
    public virtual DbSet<CuentasVinculadas> CuentasVinculadas { get; set; } = null!;
    public virtual DbSet<SucursalesMp> SucursalesMp { get; set; } = null!;
    public virtual DbSet<CajasPosMp> CajasPosMp { get; set; } = null!;
    public virtual DbSet<TerminalesPoint> TerminalesPoint { get; set; } = null!;
    public virtual DbSet<IntencionesPago> IntencionesPago { get; set; } = null!;
    public virtual DbSet<AuditoriaEventos> AuditoriaEventos { get; set; } = null!;

    // Vistas Keyless (vw_*)
    public virtual DbSet<VwPendienteCorteCaja> VwPendienteCorteCaja { get; set; } = null!;
    public virtual DbSet<VwCortesCajaResumen> VwCortesCajaResumen { get; set; } = null!;
    public virtual DbSet<VwPedidosClientesResumen> VwPedidosClientesResumen { get; set; } = null!;
    public virtual DbSet<VwReporteVentasSeparado> VwReporteVentasSeparado { get; set; } = null!;
    public virtual DbSet<VwGastosRecurrentesPendientes> VwGastosRecurrentesPendientes { get; set; } = null!;
    public virtual DbSet<VwAlertasStockBajo> VwAlertasStockBajo { get; set; } = null!;

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        // ====================================================================
        // 1. ESQUEMA [core]
        // ====================================================================

        modelBuilder.Entity<Roles>(entity =>
        {
            entity.HasKey(e => e.RolCodigo).HasName("PK_Roles");
            entity.ToTable("Roles", "core");

            entity.Property(e => e.RolCodigo).HasMaxLength(20).IsUnicode(false);
            entity.Property(e => e.Nombre).HasMaxLength(50);
            entity.Property(e => e.Descripcion).HasMaxLength(200);
        });

        modelBuilder.Entity<Negocios>(entity =>
        {
            entity.HasKey(e => e.NegocioId).HasName("PK_Negocios");
            entity.ToTable("Negocios", "core");

            entity.HasIndex(e => e.SyncId, "UQ_Negocios_SyncId").IsUnique();

            entity.Property(e => e.SyncId).HasDefaultValueSql("(newsequentialid())", "DF_Negocios_SyncId");
            entity.Property(e => e.NombreComercial).HasMaxLength(120);
            entity.Property(e => e.Giro).HasMaxLength(100);
            entity.Property(e => e.Rfc).HasMaxLength(13).IsUnicode(false);
            entity.Property(e => e.MargenGananciaDefault).HasColumnType("decimal(6, 2)").HasDefaultValue(30.00m, "DF_Negocios_Margen");
            entity.Property(e => e.ConfiguracionInicialCompleta).HasDefaultValue(false, "DF_Negocios_Init");
            entity.Property(e => e.Activo).HasDefaultValue(true, "DF_Negocios_Activo");
            entity.Property(e => e.FechaCreacionUtc).HasPrecision(0).HasDefaultValueSql("(sysutcdatetime())", "DF_Negocios_Creado");
            entity.Property(e => e.FechaActualizacionUtc).HasPrecision(0).HasDefaultValueSql("(sysutcdatetime())", "DF_Negocios_Actualizado");
        });

        modelBuilder.Entity<Sucursales>(entity =>
        {
            entity.HasKey(e => e.SucursalId).HasName("PK_Sucursales");
            entity.ToTable("Sucursales", "core");

            entity.HasIndex(e => e.SyncId, "UQ_Sucursales_SyncId").IsUnique();
            entity.HasIndex(e => new { e.NegocioId, e.CodigoSucursal }, "UQ_Sucursales_NegocioCodigo").IsUnique();

            entity.Property(e => e.SyncId).HasDefaultValueSql("(newsequentialid())", "DF_Sucursales_SyncId");
            entity.Property(e => e.CodigoSucursal).HasMaxLength(20).IsUnicode(false);
            entity.Property(e => e.Nombre).HasMaxLength(100);
            entity.Property(e => e.Direccion).HasMaxLength(250);
            entity.Property(e => e.Telefono).HasMaxLength(20).IsUnicode(false);
            entity.Property(e => e.MensajeTicketPie).HasMaxLength(250);
            entity.Property(e => e.Activo).HasDefaultValue(true, "DF_Sucursales_Activo");
            entity.Property(e => e.FechaCreacionUtc).HasPrecision(0).HasDefaultValueSql("(sysutcdatetime())", "DF_Sucursales_Creado");
            entity.Property(e => e.FechaActualizacionUtc).HasPrecision(0).HasDefaultValueSql("(sysutcdatetime())", "DF_Sucursales_Actualizado");

            entity.HasOne(d => d.Negocio).WithMany(p => p.Sucursales)
                .HasForeignKey(d => d.NegocioId)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("FK_Sucursales_Negocios");
        });

        modelBuilder.Entity<Cajas>(entity =>
        {
            entity.HasKey(e => e.CajaId).HasName("PK_Cajas");
            entity.ToTable("Cajas", "core");

            entity.HasIndex(e => e.SyncId, "UQ_Cajas_SyncId").IsUnique();
            entity.HasIndex(e => new { e.SucursalId, e.NombreCaja }, "UQ_Cajas_SucursalNombre").IsUnique();

            entity.Property(e => e.SyncId).HasDefaultValueSql("(newsequentialid())", "DF_Cajas_SyncId");
            entity.Property(e => e.NombreCaja).HasMaxLength(60);
            entity.Property(e => e.NombreEquipoWindows).HasMaxLength(100);
            entity.Property(e => e.ImpresoraNombre).HasMaxLength(150);
            entity.Property(e => e.ImpresoraModo).HasMaxLength(15).IsUnicode(false).HasDefaultValue("SPOOLER", "DF_Cajas_ModoImp");
            entity.Property(e => e.ImpresoraPuertoOIp).HasMaxLength(100);
            entity.Property(e => e.AnchoPapelMm).HasDefaultValue((short)80, "DF_Cajas_AnchoPapel");
            entity.Property(e => e.ComandoAbrirCajonHex).HasMaxLength(40).IsUnicode(false).HasDefaultValue("1B700019FA", "DF_Cajas_CajonHex");
            entity.Property(e => e.ImprimirTicketAutomatico).HasDefaultValue(true, "DF_Cajas_AutoPrint");
            entity.Property(e => e.TecladoVirtualModo).HasMaxLength(20).IsUnicode(false).HasDefaultValue("COMPLETO", "DF_Cajas_TecladoModo");
            entity.Property(e => e.MostrarPadNumericoPos).HasDefaultValue(true, "DF_Cajas_MostrarNumPad");
            entity.Property(e => e.MostrarCuadriculaRapidaPos).HasDefaultValue(true, "DF_Cajas_MostrarGrid");
            entity.Property(e => e.ColumnasCuadriculaPos).HasDefaultValue((byte)4, "DF_Cajas_ColsGrid");
            entity.Property(e => e.Activo).HasDefaultValue(true, "DF_Cajas_Activo");

            entity.HasOne(d => d.Sucursal).WithMany(p => p.Cajas)
                .HasForeignKey(d => d.SucursalId)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("FK_Cajas_Sucursales");
        });

        modelBuilder.Entity<Usuarios>(entity =>
        {
            entity.HasKey(e => e.UsuarioId).HasName("PK_Usuarios");
            entity.ToTable("Usuarios", "core");

            entity.HasIndex(e => e.SyncId, "UQ_Usuarios_SyncId").IsUnique();
            entity.HasIndex(e => e.Correo, "UX_Usuarios_Correo").IsUnique().HasFilter("([Correo] IS NOT NULL)");
            entity.HasIndex(e => e.NegocioId, "UX_Usuarios_AdminPrincipalPorNegocio").IsUnique().HasFilter("([EsAdministradorPrincipal]=(1))");

            entity.Property(e => e.SyncId).HasDefaultValueSql("(newsequentialid())", "DF_Usuarios_SyncId");
            entity.Property(e => e.RolCodigo).HasMaxLength(20).IsUnicode(false);
            entity.Property(e => e.NombreMostrar).HasMaxLength(80);
            entity.Property(e => e.Correo).HasMaxLength(150);
            entity.Property(e => e.PasswordHash).HasMaxLength(255);
            entity.Property(e => e.PinHash).HasMaxLength(255);
            entity.Property(e => e.EsAdministradorPrincipal).HasDefaultValue(false, "DF_Usuarios_AdminPrinc");
            entity.Property(e => e.ColorTarjetaHex).HasMaxLength(7).IsUnicode(false).IsFixedLength().HasDefaultValue("#2563EB", "DF_Usuarios_Color");
            entity.Property(e => e.Activo).HasDefaultValue(true, "DF_Usuarios_Activo");
            entity.Property(e => e.UltimoAccesoUtc).HasPrecision(0);
            entity.Property(e => e.FechaCreacionUtc).HasPrecision(0).HasDefaultValueSql("(sysutcdatetime())", "DF_Usuarios_Creado");
            entity.Property(e => e.FechaActualizacionUtc).HasPrecision(0).HasDefaultValueSql("(sysutcdatetime())", "DF_Usuarios_Actualizado");

            entity.HasOne(d => d.Negocio).WithMany(p => p.Usuarios)
                .HasForeignKey(d => d.NegocioId)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("FK_Usuarios_Negocios");

            entity.HasOne(d => d.Sucursal).WithMany(p => p.Usuarios)
                .HasForeignKey(d => d.SucursalId)
                .HasConstraintName("FK_Usuarios_Sucursales");

            entity.HasOne(d => d.RolCodigoNavigation).WithMany(p => p.Usuarios)
                .HasForeignKey(d => d.RolCodigo)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("FK_Usuarios_Roles");
        });

        modelBuilder.Entity<Licencias>(entity =>
        {
            entity.HasKey(e => e.ClaveLicencia).HasName("PK_Licencias");
            entity.ToTable("Licencias", "core");

            entity.Property(e => e.ClaveLicencia).HasMaxLength(64).IsUnicode(false);
            entity.Property(e => e.PlanTipo).HasMaxLength(20).IsUnicode(false);
            entity.Property(e => e.Estado).HasMaxLength(20).IsUnicode(false);
            entity.Property(e => e.MaxSucursales).HasDefaultValue((short)1, "DF_Licencias_MaxSuc");
            entity.Property(e => e.MaxCajas).HasDefaultValue((short)1, "DF_Licencias_MaxCaj");
            entity.Property(e => e.HuellaHardware).HasMaxLength(128).IsUnicode(false);
            entity.Property(e => e.FechaActivacionUtc).HasPrecision(0);
            entity.Property(e => e.FechaVencimientoUtc).HasPrecision(0);
            entity.Property(e => e.UltimaValidacionUtc).HasPrecision(0);

            entity.HasOne(d => d.Negocio).WithMany(p => p.Licencias)
                .HasForeignKey(d => d.NegocioId)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("FK_Licencias_Negocios");
        });

        // ====================================================================
        // 2. ESQUEMA [inv]
        // ====================================================================

        modelBuilder.Entity<Departamentos>(entity =>
        {
            entity.HasKey(e => e.DepartamentoId).HasName("PK_Departamentos");
            entity.ToTable("Departamentos", "inv");

            entity.HasIndex(e => e.SyncId, "UQ_Departamentos_SyncId").IsUnique();
            entity.HasIndex(e => new { e.NegocioId, e.Nombre }, "UQ_Departamentos_NegocioNombre").IsUnique();

            entity.Property(e => e.SyncId).HasDefaultValueSql("(newsequentialid())", "DF_Departamentos_SyncId");
            entity.Property(e => e.Nombre).HasMaxLength(80);
            entity.Property(e => e.Descripcion).HasMaxLength(200);
            entity.Property(e => e.ImagenRuta).HasMaxLength(300);
            entity.Property(e => e.ColorTarjetaHex).HasMaxLength(7).IsUnicode(false).IsFixedLength().HasDefaultValue("#EFF6FF", "DF_Departamentos_Color");
            entity.Property(e => e.OrdenVisual).HasDefaultValue(0, "DF_Departamentos_Orden");
            entity.Property(e => e.Activo).HasDefaultValue(true, "DF_Departamentos_Activo");

            entity.HasOne(d => d.Negocio).WithMany(p => p.Departamentos)
                .HasForeignKey(d => d.NegocioId)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("FK_Departamentos_Negocios");
        });

        modelBuilder.Entity<Productos>(entity =>
        {
            entity.HasKey(e => e.CodigoProducto).HasName("PK_Productos");
            entity.ToTable("Productos", "inv");

            entity.HasIndex(e => e.SyncId, "UQ_Productos_SyncId").IsUnique();
            entity.HasIndex(e => e.DepartamentoId, "IX_Productos_Departamento");

            entity.Property(e => e.CodigoProducto).HasMaxLength(50).IsUnicode(false);
            entity.Property(e => e.SyncId).HasDefaultValueSql("(newsequentialid())", "DF_Productos_SyncId");
            entity.Property(e => e.Nombre).HasMaxLength(150);
            entity.Property(e => e.Descripcion).HasMaxLength(300);
            entity.Property(e => e.TipoCodigoBarras).HasMaxLength(15).IsUnicode(false).HasDefaultValue("EAN13", "DF_Productos_TipoCod");
            entity.Property(e => e.CodigoAutogenerado).HasDefaultValue(false, "DF_Productos_AutoCod");
            entity.Property(e => e.EsServicio).HasDefaultValue(false, "DF_Productos_EsServicio");
            entity.Property(e => e.ControlaStock).HasDefaultValue(true, "DF_Productos_ControlaStock");
            entity.Property(e => e.UnidadMedida).HasMaxLength(15).IsUnicode(false).HasDefaultValue("PZA", "DF_Productos_Unidad");
            entity.Property(e => e.CostoCompra).HasColumnType("decimal(12, 2)").HasDefaultValue(0.00m, "DF_Productos_Costo");
            entity.Property(e => e.PrecioVenta).HasColumnType("decimal(12, 2)");
            entity.Property(e => e.ImagenRuta).HasMaxLength(300);
            entity.Property(e => e.ColorTarjetaHex).HasMaxLength(7).IsUnicode(false).IsFixedLength().HasDefaultValue("#F8FAFC", "DF_Productos_Color");
            entity.Property(e => e.PermiteVentaPorMonto).HasDefaultValue(false, "DF_Productos_VentaMonto");
            entity.Property(e => e.Activo).HasDefaultValue(true, "DF_Productos_Activo");
            entity.Property(e => e.FechaCreacionUtc).HasPrecision(0).HasDefaultValueSql("(sysutcdatetime())", "DF_Productos_Creado");
            entity.Property(e => e.FechaActualizacionUtc).HasPrecision(0).HasDefaultValueSql("(sysutcdatetime())", "DF_Productos_Actualizado");

            entity.HasOne(d => d.Negocio).WithMany(p => p.Productos)
                .HasForeignKey(d => d.NegocioId)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("FK_Productos_Negocios");

            entity.HasOne(d => d.Departamento).WithMany(p => p.Productos)
                .HasForeignKey(d => d.DepartamentoId)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("FK_Productos_Departamentos");
        });

        modelBuilder.Entity<InventarioSucursal>(entity =>
        {
            entity.HasKey(e => new { e.SucursalId, e.CodigoProducto }).HasName("PK_InventarioSucursal");
            entity.ToTable("InventarioSucursal", "inv");

            entity.Property(e => e.CodigoProducto).HasMaxLength(50).IsUnicode(false);
            entity.Property(e => e.StockActual).HasColumnType("decimal(12, 3)").HasDefaultValue(0.000m, "DF_InvSuc_StockActual");
            entity.Property(e => e.StockReservado).HasColumnType("decimal(12, 3)").HasDefaultValue(0.000m, "DF_InvSuc_StockReservado");
            entity.Property(e => e.StockDisponible).HasColumnType("decimal(13, 3)").HasComputedColumnSql("([StockActual]-[StockReservado])", stored: true);
            entity.Property(e => e.StockMinimo).HasColumnType("decimal(12, 3)").HasDefaultValue(0.000m, "DF_InvSuc_StockMinimo");
            entity.Property(e => e.PrecioVentaSucursal).HasColumnType("decimal(12, 2)");
            entity.Property(e => e.FechaActualizacionUtc).HasPrecision(0).HasDefaultValueSql("(sysutcdatetime())", "DF_InvSuc_Actualizado");

            entity.HasOne(d => d.Sucursal).WithMany(p => p.InventarioSucursal)
                .HasForeignKey(d => d.SucursalId)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("FK_InvSuc_Sucursales");

            entity.HasOne(d => d.CodigoProductoNavigation).WithMany(p => p.InventarioSucursal)
                .HasForeignKey(d => d.CodigoProducto)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("FK_InvSuc_Productos");
        });

        modelBuilder.Entity<KardexInventario>(entity =>
        {
            entity.HasKey(e => e.KardexId).HasName("PK_KardexInventario");
            entity.ToTable("KardexInventario", "inv");

            entity.HasIndex(e => new { e.SucursalId, e.CodigoProducto, e.FechaHoraUtc }, "IX_Kardex_SucursalProductoFecha")
                .IsDescending(false, false, true);

            entity.Property(e => e.CodigoProducto).HasMaxLength(50).IsUnicode(false);
            entity.Property(e => e.TipoMovimiento).HasMaxLength(25).IsUnicode(false);
            entity.Property(e => e.Cantidad).HasColumnType("decimal(12, 3)");
            entity.Property(e => e.StockActualPrevio).HasColumnType("decimal(12, 3)");
            entity.Property(e => e.StockActualPosterior).HasColumnType("decimal(12, 3)");
            entity.Property(e => e.StockReservadoPrevio).HasColumnType("decimal(12, 3)");
            entity.Property(e => e.StockReservadoPosterior).HasColumnType("decimal(12, 3)");
            entity.Property(e => e.ReferenciaTipo).HasMaxLength(25).IsUnicode(false);
            entity.Property(e => e.Motivo).HasMaxLength(200);
            entity.Property(e => e.FechaHoraUtc).HasPrecision(3).HasDefaultValueSql("(sysutcdatetime())", "DF_Kardex_Fecha");

            entity.HasOne(d => d.Sucursal).WithMany(p => p.KardexInventario)
                .HasForeignKey(d => d.SucursalId)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("FK_Kardex_Sucursales");

            entity.HasOne(d => d.CodigoProductoNavigation).WithMany(p => p.KardexInventario)
                .HasForeignKey(d => d.CodigoProducto)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("FK_Kardex_Productos");

            entity.HasOne(d => d.Usuario).WithMany(p => p.KardexInventario)
                .HasForeignKey(d => d.UsuarioId)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("FK_Kardex_Usuarios");
        });

        // ====================================================================
        // 3. ESQUEMA [promo]
        // ====================================================================

        modelBuilder.Entity<Promociones>(entity =>
        {
            entity.HasKey(e => e.PromocionId).HasName("PK_Promociones");
            entity.ToTable("Promociones", "promo");

            entity.HasIndex(e => e.SyncId, "UQ_Promos_SyncId").IsUnique();

            entity.Property(e => e.SyncId).HasDefaultValueSql("(newsequentialid())", "DF_Promos_SyncId");
            entity.Property(e => e.Nombre).HasMaxLength(120);
            entity.Property(e => e.Descripcion).HasMaxLength(300);
            entity.Property(e => e.TipoPromocion).HasMaxLength(20).IsUnicode(false);
            entity.Property(e => e.Alcance).HasMaxLength(25).IsUnicode(false);
            entity.Property(e => e.ValorDescuento).HasColumnType("decimal(12, 2)");
            entity.Property(e => e.MontoMinimoCompra).HasColumnType("decimal(12, 2)");
            entity.Property(e => e.CantidadMinimaCompra).HasColumnType("decimal(12, 3)");
            entity.Property(e => e.FechaInicio).HasPrecision(0);
            entity.Property(e => e.FechaFin).HasPrecision(0);
            entity.Property(e => e.Activa).HasDefaultValue(true, "DF_Promos_Activa");
            entity.Property(e => e.VecesReactivada).HasDefaultValue(0, "DF_Promos_Reactivada");
            entity.Property(e => e.FechaUltimaReactivacionUtc).HasPrecision(0);
            entity.Property(e => e.FechaCreacionUtc).HasPrecision(0).HasDefaultValueSql("(sysutcdatetime())", "DF_Promos_Creado");
            entity.Property(e => e.FechaActualizacionUtc).HasPrecision(0).HasDefaultValueSql("(sysutcdatetime())", "DF_Promos_Actualizado");

            entity.HasOne(d => d.Negocio).WithMany(p => p.Promociones)
                .HasForeignKey(d => d.NegocioId)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("FK_Promos_Negocios");

            entity.HasOne(d => d.CreadoPorUsuario).WithMany(p => p.Promociones)
                .HasForeignKey(d => d.CreadoPorUsuarioId)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("FK_Promos_Usuarios");
        });

        modelBuilder.Entity<PromocionProductosCondicion>(entity =>
        {
            entity.HasKey(e => new { e.PromocionId, e.CodigoProducto }).HasName("PK_PromocionProductosCondicion");
            entity.ToTable("PromocionProductosCondicion", "promo");

            entity.Property(e => e.CodigoProducto).HasMaxLength(50).IsUnicode(false);
            entity.Property(e => e.CantidadRequerida).HasColumnType("decimal(12, 3)").HasDefaultValue(1.000m, "DF_PromoCond_Cant");

            entity.HasOne(d => d.Promocion).WithMany(p => p.PromocionProductosCondicion)
                .HasForeignKey(d => d.PromocionId)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("FK_PromoCond_Promociones");

            entity.HasOne(d => d.CodigoProductoNavigation).WithMany(p => p.PromocionProductosCondicion)
                .HasForeignKey(d => d.CodigoProducto)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("FK_PromoCond_Productos");
        });

        modelBuilder.Entity<PromocionProductosBeneficio>(entity =>
        {
            entity.HasKey(e => new { e.PromocionId, e.CodigoProducto }).HasName("PK_PromocionProductosBeneficio");
            entity.ToTable("PromocionProductosBeneficio", "promo");

            entity.Property(e => e.CodigoProducto).HasMaxLength(50).IsUnicode(false);
            entity.Property(e => e.CantidadBeneficio).HasColumnType("decimal(12, 3)").HasDefaultValue(1.000m, "DF_PromoBen_Cant");
            entity.Property(e => e.EsRegalo).HasDefaultValue(false, "DF_PromoBen_Regalo");

            entity.HasOne(d => d.Promocion).WithMany(p => p.PromocionProductosBeneficio)
                .HasForeignKey(d => d.PromocionId)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("FK_PromoBen_Promociones");

            entity.HasOne(d => d.CodigoProductoNavigation).WithMany(p => p.PromocionProductosBeneficio)
                .HasForeignKey(d => d.CodigoProducto)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("FK_PromoBen_Productos");
        });

        modelBuilder.Entity<HistorialReactivaciones>(entity =>
        {
            entity.HasKey(e => e.HistorialReactivacionId).HasName("PK_HistorialReactivaciones");
            entity.ToTable("HistorialReactivaciones", "promo");

            entity.Property(e => e.FechaInicioAnterior).HasPrecision(0);
            entity.Property(e => e.FechaFinAnterior).HasPrecision(0);
            entity.Property(e => e.FechaInicioNueva).HasPrecision(0);
            entity.Property(e => e.FechaFinNueva).HasPrecision(0);
            entity.Property(e => e.Motivo).HasMaxLength(200);
            entity.Property(e => e.FechaRegistroUtc).HasPrecision(0).HasDefaultValueSql("(sysutcdatetime())", "DF_PromoReact_Fecha");

            entity.HasOne(d => d.Promocion).WithMany(p => p.HistorialReactivaciones)
                .HasForeignKey(d => d.PromocionId)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("FK_PromoReact_Promociones");

            entity.HasOne(d => d.Usuario).WithMany(p => p.HistorialReactivaciones)
                .HasForeignKey(d => d.UsuarioId)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("FK_PromoReact_Usuarios");
        });

        modelBuilder.Entity<HistorialAplicaciones>(entity =>
        {
            entity.HasKey(e => e.HistorialPromoId).HasName("PK_HistorialAplicaciones");
            entity.ToTable("HistorialAplicaciones", "promo");

            entity.Property(e => e.NombrePromocionSnapshot).HasMaxLength(120);
            entity.Property(e => e.TipoPromocionSnapshot).HasMaxLength(20).IsUnicode(false);
            entity.Property(e => e.MontoDescontado).HasColumnType("decimal(12, 2)");
            entity.Property(e => e.FechaAplicacionUtc).HasPrecision(0).HasDefaultValueSql("(sysutcdatetime())", "DF_HistPromo_Fecha");

            entity.HasOne(d => d.Promocion).WithMany(p => p.HistorialAplicaciones)
                .HasForeignKey(d => d.PromocionId)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("FK_HistPromo_Promocion");

            entity.HasOne(d => d.Venta).WithMany(p => p.HistorialAplicaciones)
                .HasForeignKey(d => d.VentaId)
                .HasConstraintName("FK_HistPromo_Venta");

            entity.HasOne(d => d.PedidoCliente).WithMany(p => p.HistorialAplicaciones)
                .HasForeignKey(d => d.PedidoClienteId)
                .HasConstraintName("FK_HistPromo_Pedido");
        });

        // ====================================================================
        // 4. ESQUEMA [prov]
        // ====================================================================

        modelBuilder.Entity<Proveedores>(entity =>
        {
            entity.HasKey(e => e.ProveedorId).HasName("PK_Proveedores");
            entity.ToTable("Proveedores", "prov");

            entity.HasIndex(e => e.SyncId, "UQ_Proveedores_SyncId").IsUnique();

            entity.Property(e => e.SyncId).HasDefaultValueSql("(newsequentialid())", "DF_Proveedores_SyncId");
            entity.Property(e => e.NombreComercial).HasMaxLength(120);
            entity.Property(e => e.NombreContacto).HasMaxLength(100);
            entity.Property(e => e.Telefono).HasMaxLength(20).IsUnicode(false);
            entity.Property(e => e.Correo).HasMaxLength(150);
            entity.Property(e => e.Rfc).HasMaxLength(13).IsUnicode(false);
            entity.Property(e => e.Notas).HasMaxLength(300);
            entity.Property(e => e.Activo).HasDefaultValue(true, "DF_Proveedores_Activo");
            entity.Property(e => e.FechaCreacionUtc).HasPrecision(0).HasDefaultValueSql("(sysutcdatetime())", "DF_Proveedores_Creado");

            entity.HasOne(d => d.Negocio).WithMany(p => p.Proveedores)
                .HasForeignKey(d => d.NegocioId)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("FK_Proveedores_Negocios");
        });

        modelBuilder.Entity<OrdenesCompra>(entity =>
        {
            entity.HasKey(e => e.OrdenCompraId).HasName("PK_OrdenesCompra");
            entity.ToTable("OrdenesCompra", "prov");

            entity.HasIndex(e => e.SyncId, "UQ_OrdComp_SyncId").IsUnique();
            entity.HasIndex(e => new { e.SucursalId, e.FolioOrden }, "UQ_OrdComp_SucursalFolio").IsUnique();

            entity.Property(e => e.SyncId).HasDefaultValueSql("(newsequentialid())", "DF_OrdComp_SyncId");
            entity.Property(e => e.FolioOrden).HasMaxLength(30).IsUnicode(false);
            entity.Property(e => e.FechaEmisionUtc).HasPrecision(0).HasDefaultValueSql("(sysutcdatetime())", "DF_OrdComp_Fecha");
            entity.Property(e => e.Estado).HasMaxLength(20).IsUnicode(false).HasDefaultValue("PENDIENTE", "DF_OrdComp_Estado");
            entity.Property(e => e.Observaciones).HasMaxLength(300);

            entity.HasOne(d => d.Sucursal).WithMany(p => p.OrdenesCompra)
                .HasForeignKey(d => d.SucursalId)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("FK_OrdComp_Sucursales");

            entity.HasOne(d => d.Proveedor).WithMany(p => p.OrdenesCompra)
                .HasForeignKey(d => d.ProveedorId)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("FK_OrdComp_Proveedores");

            entity.HasOne(d => d.Usuario).WithMany(p => p.OrdenesCompra)
                .HasForeignKey(d => d.UsuarioId)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("FK_OrdComp_Usuarios");
        });

        modelBuilder.Entity<DetalleOrdenesCompra>(entity =>
        {
            entity.HasKey(e => new { e.OrdenCompraId, e.CodigoProducto }).HasName("PK_DetalleOrdenesCompra");
            entity.ToTable("DetalleOrdenesCompra", "prov");

            entity.Property(e => e.CodigoProducto).HasMaxLength(50).IsUnicode(false);
            entity.Property(e => e.CantidadSolicitada).HasColumnType("decimal(12, 3)");
            entity.Property(e => e.CostoUnitarioEstimado).HasColumnType("decimal(12, 2)");
            entity.Property(e => e.SubtotalEstimado).HasColumnType("decimal(14, 2)")
                .HasComputedColumnSql("(CONVERT([decimal](14,2),[CantidadSolicitada]*[CostoUnitarioEstimado]))", stored: true);

            entity.HasOne(d => d.OrdenCompra).WithMany(p => p.DetalleOrdenesCompra)
                .HasForeignKey(d => d.OrdenCompraId)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("FK_DetOrdComp_Orden");

            entity.HasOne(d => d.CodigoProductoNavigation).WithMany(p => p.DetalleOrdenesCompra)
                .HasForeignKey(d => d.CodigoProducto)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("FK_DetOrdComp_Prod");
        });

        // ====================================================================
        // 5. ESQUEMA [pos]
        // ====================================================================

        modelBuilder.Entity<MetodosPago>(entity =>
        {
            entity.HasKey(e => e.MetodoPagoCodigo).HasName("PK_MetodosPago");
            entity.ToTable("MetodosPago", "pos");

            entity.Property(e => e.MetodoPagoCodigo).HasMaxLength(20).IsUnicode(false);
            entity.Property(e => e.Nombre).HasMaxLength(50);
            entity.Property(e => e.RequiereTerminal).HasDefaultValue(false, "DF_MetPago_Term");
            entity.Property(e => e.Activo).HasDefaultValue(true, "DF_MetPago_Act");
        });

        modelBuilder.Entity<NaturalezasMovimientoCaja>(entity =>
        {
            entity.HasKey(e => e.NaturalezaCodigo).HasName("PK_NaturalezasMovimientoCaja");
            entity.ToTable("NaturalezasMovimientoCaja", "pos");

            entity.Property(e => e.NaturalezaCodigo).HasMaxLength(30).IsUnicode(false);
            entity.Property(e => e.Nombre).HasMaxLength(80);
        });

        modelBuilder.Entity<CategoriasMovimientoCaja>(entity =>
        {
            entity.HasKey(e => e.CategoriaMovimientoId).HasName("PK_CategoriasMovimientoCaja");
            entity.ToTable("CategoriasMovimientoCaja", "pos");

            entity.HasAlternateKey(e => new { e.CategoriaMovimientoId, e.NaturalezaCodigo })
                .HasName("UQ_CatMovCaja_IdNaturaleza");

            entity.HasIndex(e => e.SyncId, "UQ_CatMovCaja_SyncId").IsUnique();
            entity.HasIndex(e => new { e.NegocioId, e.NaturalezaCodigo, e.Nombre }, "UQ_CatMovCaja_NegocioNatNombre").IsUnique();

            entity.Property(e => e.SyncId).HasDefaultValueSql("(newsequentialid())", "DF_CatMovCaja_SyncId");
            entity.Property(e => e.NaturalezaCodigo).HasMaxLength(30).IsUnicode(false);
            entity.Property(e => e.Nombre).HasMaxLength(80);
            entity.Property(e => e.Descripcion).HasMaxLength(200);
            entity.Property(e => e.RequiereAutorizacionAdmin).HasDefaultValue(false, "DF_CatMovCaja_Auth");
            entity.Property(e => e.RequiereConcepto).HasDefaultValue(false, "DF_CatMovCaja_ReqConcepto");
            entity.Property(e => e.Activo).HasDefaultValue(true, "DF_CatMovCaja_Activo");
            entity.Property(e => e.FechaCreacionUtc).HasPrecision(0).HasDefaultValueSql("(sysutcdatetime())", "DF_CatMovCaja_Creado");

            entity.HasOne(d => d.Negocio).WithMany(p => p.CategoriasMovimientoCaja)
                .HasForeignKey(d => d.NegocioId)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("FK_CatMovCaja_Negocio");

            entity.HasOne(d => d.NaturalezaCodigoNavigation).WithMany(p => p.CategoriasMovimientoCaja)
                .HasForeignKey(d => d.NaturalezaCodigo)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("FK_CatMovCaja_Naturaleza");
        });

        modelBuilder.Entity<GastosRecurrentes>(entity =>
        {
            entity.HasKey(e => e.GastoRecurrenteId).HasName("PK_GastosRecurrentes");
            entity.ToTable("GastosRecurrentes", "pos");

            entity.HasIndex(e => e.SyncId, "UQ_GasRec_SyncId").IsUnique();
            entity.HasIndex(e => new { e.SucursalId, e.ProximaFechaPago }, "IX_GastosRecurrentes_SucursalProximo")
                .HasFilter("([Activo]=(1))");

            entity.Property(e => e.SyncId).HasDefaultValueSql("(newsequentialid())", "DF_GasRec_SyncId");
            entity.Property(e => e.NaturalezaCodigo).HasMaxLength(30).IsUnicode(false).HasDefaultValue("GASTO_OPERATIVO", "DF_GasRec_Nat");
            entity.Property(e => e.ConceptoBase).HasMaxLength(200);
            entity.Property(e => e.MontoEstimado).HasColumnType("decimal(12, 2)");
            entity.Property(e => e.EsMontoVariable).HasDefaultValue(false, "DF_GasRec_Var");
            entity.Property(e => e.Frecuencia).HasMaxLength(15).IsUnicode(false);
            entity.Property(e => e.DiasAnticipacionAlerta).HasDefaultValue((byte)3, "DF_GasRec_Alerta");
            entity.Property(e => e.Activo).HasDefaultValue(true, "DF_GasRec_Activo");
            entity.Property(e => e.FechaCreacionUtc).HasPrecision(0).HasDefaultValueSql("(sysutcdatetime())", "DF_GasRec_Creado");

            entity.HasOne(d => d.Sucursal).WithMany(p => p.GastosRecurrentes)
                .HasForeignKey(d => d.SucursalId)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("FK_GasRec_Sucursales");

            entity.HasOne(d => d.CreadoPorUsuario).WithMany(p => p.GastosRecurrentes)
                .HasForeignKey(d => d.CreadoPorUsuarioId)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("FK_GasRec_Usuario");

            entity.HasOne(d => d.CategoriaMovimiento).WithMany(p => p.GastosRecurrentes)
                .HasPrincipalKey(p => new { p.CategoriaMovimientoId, p.NaturalezaCodigo })
                .HasForeignKey(d => new { d.CategoriaMovimientoId, d.NaturalezaCodigo })
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("FK_GasRec_Categoria");
        });

        modelBuilder.Entity<AccesosRapidosPos>(entity =>
        {
            entity.HasKey(e => e.AccesoRapidoId).HasName("PK_AccesosRapidosPos");
            entity.ToTable("AccesosRapidosPos", "pos");

            entity.HasIndex(e => new { e.SucursalId, e.PosicionOrden }, "IX_AccesosRapidosPos_SucursalOrden")
                .HasFilter("([Activo]=(1))");

            entity.Property(e => e.TipoAcceso).HasMaxLength(20).IsUnicode(false);
            entity.Property(e => e.CodigoProducto).HasMaxLength(50).IsUnicode(false);
            entity.Property(e => e.EtiquetaCorta).HasMaxLength(40);
            entity.Property(e => e.ColorTarjetaHex).HasMaxLength(7).IsUnicode(false).IsFixedLength().HasDefaultValue("#EFF6FF", "DF_AccRap_Color");
            entity.Property(e => e.PosicionOrden).HasDefaultValue(0, "DF_AccRap_Orden");
            entity.Property(e => e.Activo).HasDefaultValue(true, "DF_AccRap_Activo");

            entity.HasOne(d => d.Sucursal).WithMany(p => p.AccesosRapidosPos)
                .HasForeignKey(d => d.SucursalId)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("FK_AccRap_Sucursal");

            entity.HasOne(d => d.CodigoProductoNavigation).WithMany(p => p.AccesosRapidosPos)
                .HasForeignKey(d => d.CodigoProducto)
                .HasConstraintName("FK_AccRap_Producto");

            entity.HasOne(d => d.Departamento).WithMany(p => p.AccesosRapidosPos)
                .HasForeignKey(d => d.DepartamentoId)
                .HasConstraintName("FK_AccRap_Departamento");
        });

        modelBuilder.Entity<CortesCaja>(entity =>
        {
            entity.HasKey(e => e.CorteCajaId).HasName("PK_CortesCaja");
            entity.ToTable("CortesCaja", "pos");

            entity.HasIndex(e => e.SyncId, "UQ_CorteCaja_SyncId").IsUnique();
            entity.HasIndex(e => new { e.CajaId, e.FechaCierreUtc }, "IX_CortesCaja_CajaFecha")
                .IsDescending(false, true);

            entity.Property(e => e.SyncId).HasDefaultValueSql("(newsequentialid())", "DF_CorteCaja_SyncId");
            entity.Property(e => e.FechaInicioPeriodoUtc).HasPrecision(0);
            entity.Property(e => e.FechaCierreUtc).HasPrecision(0).HasDefaultValueSql("(sysutcdatetime())", "DF_CorteCaja_FecCie");
            entity.Property(e => e.TotalVentasEfectivo).HasColumnType("decimal(12, 2)").HasDefaultValue(0.00m, "DF_CorteCaja_VenEf");
            entity.Property(e => e.TotalVentasTarjetaMp).HasColumnType("decimal(12, 2)").HasDefaultValue(0.00m, "DF_CorteCaja_VenMp");
            entity.Property(e => e.TotalVentasTransf).HasColumnType("decimal(12, 2)").HasDefaultValue(0.00m, "DF_CorteCaja_VenTr");
            entity.Property(e => e.TotalIngresosExtra).HasColumnType("decimal(12, 2)").HasDefaultValue(0.00m, "DF_CorteCaja_IngEx");
            entity.Property(e => e.TotalGastosOperativos).HasColumnType("decimal(12, 2)").HasDefaultValue(0.00m, "DF_CorteCaja_GasOp");
            entity.Property(e => e.TotalRetirosCaja).HasColumnType("decimal(12, 2)").HasDefaultValue(0.00m, "DF_CorteCaja_RetCa");
            entity.Property(e => e.TotalDevolucionesEf).HasColumnType("decimal(12, 2)").HasDefaultValue(0.00m, "DF_CorteCaja_DevEf");
            entity.Property(e => e.EfectivoEsperado).HasColumnType("decimal(12, 2)");
            entity.Property(e => e.EfectivoContado).HasColumnType("decimal(12, 2)");
            entity.Property(e => e.DiferenciaCierre).HasColumnType("decimal(13, 2)")
                .HasComputedColumnSql("([EfectivoContado]-[EfectivoEsperado])", stored: true);
            entity.Property(e => e.ObservacionesCierre).HasMaxLength(300);

            entity.HasOne(d => d.Caja).WithMany(p => p.CortesCaja)
                .HasForeignKey(d => d.CajaId)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("FK_CorteCaja_Cajas");

            entity.HasOne(d => d.UsuarioCierre).WithMany(p => p.CortesCaja)
                .HasForeignKey(d => d.UsuarioCierreId)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("FK_CorteCaja_Usuario");
        });

        modelBuilder.Entity<AperturasCajon>(entity =>
        {
            entity.HasKey(e => e.AperturaCajonId).HasName("PK_AperturasCajon");
            entity.ToTable("AperturasCajon", "pos");

            entity.HasIndex(e => new { e.CajaId, e.CorteCajaId, e.FechaHoraUtc }, "IX_AperturasCajon_CajaCorteFecha");

            entity.Property(e => e.MotivoApertura).HasMaxLength(25).IsUnicode(false);
            entity.Property(e => e.ReferenciaTipo).HasMaxLength(25).IsUnicode(false);
            entity.Property(e => e.Observacion).HasMaxLength(200);
            entity.Property(e => e.FechaHoraUtc).HasPrecision(3).HasDefaultValueSql("(sysutcdatetime())", "DF_ApCajon_Fecha");

            entity.HasOne(d => d.Caja).WithMany(p => p.AperturasCajon)
                .HasForeignKey(d => d.CajaId)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("FK_ApCajon_Caja");

            entity.HasOne(d => d.CorteCaja).WithMany(p => p.AperturasCajon)
                .HasForeignKey(d => d.CorteCajaId)
                .HasConstraintName("FK_ApCajon_Corte");

            entity.HasOne(d => d.Usuario).WithMany(p => p.AperturasCajon)
                .HasForeignKey(d => d.UsuarioId)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("FK_ApCajon_Usuario");
        });

        modelBuilder.Entity<MovimientosCaja>(entity =>
        {
            entity.HasKey(e => e.MovimientoCajaId).HasName("PK_MovimientosCaja");
            entity.ToTable("MovimientosCaja", "pos");

            entity.HasIndex(e => e.SyncId, "UQ_MovCaja_SyncId").IsUnique();
            entity.HasIndex(e => new { e.CajaId, e.CorteCajaId, e.FechaHoraUtc }, "IX_MovimientosCaja_CajaCorteFecha");
            entity.HasIndex(e => e.CategoriaMovimientoId, "IX_MovimientosCaja_Categoria").HasFilter("([CategoriaMovimientoId] IS NOT NULL)");
            entity.HasIndex(e => new { e.GastoRecurrenteId, e.FechaHoraUtc }, "IX_MovimientosCaja_GastoRecurrente")
                .IsDescending(false, true)
                .HasFilter("([GastoRecurrenteId] IS NOT NULL)");

            entity.Property(e => e.SyncId).HasDefaultValueSql("(newsequentialid())", "DF_MovCaja_SyncId");
            entity.Property(e => e.NaturalezaCodigo).HasMaxLength(30).IsUnicode(false);
            entity.Property(e => e.Concepto).HasMaxLength(200);
            entity.Property(e => e.SaldoPrevio).HasColumnType("decimal(12, 2)");
            entity.Property(e => e.MontoNeto).HasColumnType("decimal(12, 2)");
            entity.Property(e => e.SaldoPosterior).HasColumnType("decimal(12, 2)");
            entity.Property(e => e.ReferenciaTipo).HasMaxLength(25).IsUnicode(false);
            entity.Property(e => e.FechaHoraUtc).HasPrecision(3).HasDefaultValueSql("(sysutcdatetime())", "DF_MovCaja_Fecha");

            entity.HasOne(d => d.Caja).WithMany(p => p.MovimientosCaja)
                .HasForeignKey(d => d.CajaId)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("FK_MovCaja_Caja");

            entity.HasOne(d => d.CorteCaja).WithMany(p => p.MovimientosCaja)
                .HasForeignKey(d => d.CorteCajaId)
                .HasConstraintName("FK_MovCaja_Corte");

            entity.HasOne(d => d.Usuario).WithMany(p => p.MovimientosCajaUsuario)
                .HasForeignKey(d => d.UsuarioId)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("FK_MovCaja_Usuario");

            entity.HasOne(d => d.AutorizadoPorUsuario).WithMany(p => p.MovimientosCajaAutorizadoPorUsuario)
                .HasForeignKey(d => d.AutorizadoPorUsuarioId)
                .HasConstraintName("FK_MovCaja_Autorizador");

            entity.HasOne(d => d.NaturalezaCodigoNavigation).WithMany(p => p.MovimientosCaja)
                .HasForeignKey(d => d.NaturalezaCodigo)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("FK_MovCaja_Naturaleza");

            entity.HasOne(d => d.CategoriaMovimiento).WithMany(p => p.MovimientosCaja)
                .HasPrincipalKey(p => new { p.CategoriaMovimientoId, p.NaturalezaCodigo })
                .HasForeignKey(d => new { d.CategoriaMovimientoId, d.NaturalezaCodigo })
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("FK_MovCaja_CategoriaNaturaleza");

            entity.HasOne(d => d.GastoRecurrente).WithMany(p => p.MovimientosCaja)
                .HasForeignKey(d => d.GastoRecurrenteId)
                .HasConstraintName("FK_MovCaja_GastoRecurrente");
        });

        modelBuilder.Entity<Compras>(entity =>
        {
            entity.HasKey(e => e.CompraId).HasName("PK_Compras");
            entity.ToTable("Compras", "pos");

            entity.HasIndex(e => e.SyncId, "UQ_Compras_SyncId").IsUnique();

            entity.Property(e => e.SyncId).HasDefaultValueSql("(newsequentialid())", "DF_Compras_SyncId");
            entity.Property(e => e.FolioDocumento).HasMaxLength(40).IsUnicode(false);
            entity.Property(e => e.TotalCompra).HasColumnType("decimal(12, 2)");
            entity.Property(e => e.PagadaDesdeCaja).HasDefaultValue(false, "DF_Compras_Caja");
            entity.Property(e => e.Estado).HasMaxLength(15).IsUnicode(false).HasDefaultValue("REGISTRADA", "DF_Compras_Estado");
            entity.Property(e => e.FechaCompraUtc).HasPrecision(0).HasDefaultValueSql("(sysutcdatetime())", "DF_Compras_Fecha");
            entity.Property(e => e.Notas).HasMaxLength(300);

            entity.HasOne(d => d.Sucursal).WithMany(p => p.Compras)
                .HasForeignKey(d => d.SucursalId)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("FK_Compras_Sucursales");

            entity.HasOne(d => d.Proveedor).WithMany(p => p.Compras)
                .HasForeignKey(d => d.ProveedorId)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("FK_Compras_Proveedores");

            entity.HasOne(d => d.OrdenCompra).WithMany(p => p.Compras)
                .HasForeignKey(d => d.OrdenCompraId)
                .HasConstraintName("FK_Compras_OrdenCompra");

            entity.HasOne(d => d.Caja).WithMany(p => p.Compras)
                .HasForeignKey(d => d.CajaId)
                .HasConstraintName("FK_Compras_Cajas");

            entity.HasOne(d => d.CorteCaja).WithMany(p => p.Compras)
                .HasForeignKey(d => d.CorteCajaId)
                .HasConstraintName("FK_Compras_CorteCaja");

            entity.HasOne(d => d.Usuario).WithMany(p => p.Compras)
                .HasForeignKey(d => d.UsuarioId)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("FK_Compras_Usuarios");
        });

        modelBuilder.Entity<DetalleCompras>(entity =>
        {
            entity.HasKey(e => e.DetalleCompraId).HasName("PK_DetalleCompras");
            entity.ToTable("DetalleCompras", "pos");

            entity.Property(e => e.CodigoProducto).HasMaxLength(50).IsUnicode(false);
            entity.Property(e => e.Cantidad).HasColumnType("decimal(12, 3)");
            entity.Property(e => e.CostoUnitario).HasColumnType("decimal(12, 2)");
            entity.Property(e => e.Subtotal).HasColumnType("decimal(14, 2)")
                .HasComputedColumnSql("(CONVERT([decimal](14,2),[Cantidad]*[CostoUnitario]))", stored: true);

            entity.HasOne(d => d.Compra).WithMany(p => p.DetalleCompras)
                .HasForeignKey(d => d.CompraId)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("FK_DetCompras_Compra");

            entity.HasOne(d => d.CodigoProductoNavigation).WithMany(p => p.DetalleCompras)
                .HasForeignKey(d => d.CodigoProducto)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("FK_DetCompras_Prod");
        });

        modelBuilder.Entity<Ventas>(entity =>
        {
            entity.HasKey(e => e.VentaId).HasName("PK_Ventas");
            entity.ToTable("Ventas", "pos");

            entity.HasIndex(e => e.SyncId, "UQ_Ventas_SyncId").IsUnique();
            entity.HasIndex(e => new { e.SucursalId, e.FolioVenta }, "UQ_Ventas_SucursalFolio").IsUnique();
            entity.HasIndex(e => new { e.SucursalId, e.FechaHoraUtc }, "IX_Ventas_SucursalFecha")
                .IsDescending(false, true);
            entity.HasIndex(e => new { e.CajaId, e.CorteCajaId, e.FechaHoraUtc }, "IX_Ventas_CajaCorte");

            entity.Property(e => e.SyncId).HasDefaultValueSql("(newsequentialid())", "DF_Ventas_SyncId");
            entity.Property(e => e.FolioVenta).HasMaxLength(30).IsUnicode(false);
            entity.Property(e => e.SubtotalBruto).HasColumnType("decimal(12, 2)");
            entity.Property(e => e.DescuentoRapidoGlobal).HasColumnType("decimal(12, 2)").HasDefaultValue(0.00m, "DF_Ventas_DescRap");
            entity.Property(e => e.DescuentoPromociones).HasColumnType("decimal(12, 2)").HasDefaultValue(0.00m, "DF_Ventas_DescPromo");
            entity.Property(e => e.TotalVenta).HasColumnType("decimal(14, 2)")
                .HasComputedColumnSql("(([SubtotalBruto]-[DescuentoRapidoGlobal])-[DescuentoPromociones])", stored: true);
            entity.Property(e => e.Estado).HasMaxLength(20).IsUnicode(false).HasDefaultValue("COMPLETADA", "DF_Ventas_Estado");
            entity.Property(e => e.FechaHoraUtc).HasPrecision(0).HasDefaultValueSql("(sysutcdatetime())", "DF_Ventas_Fecha");
            entity.Property(e => e.MotivoCancelacion).HasMaxLength(200);

            entity.HasOne(d => d.Sucursal).WithMany(p => p.Ventas)
                .HasForeignKey(d => d.SucursalId)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("FK_Ventas_Sucursales");

            entity.HasOne(d => d.Caja).WithMany(p => p.Ventas)
                .HasForeignKey(d => d.CajaId)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("FK_Ventas_Cajas");

            entity.HasOne(d => d.CorteCaja).WithMany(p => p.Ventas)
                .HasForeignKey(d => d.CorteCajaId)
                .HasConstraintName("FK_Ventas_CorteCaja");

            entity.HasOne(d => d.Usuario).WithMany(p => p.Ventas)
                .HasForeignKey(d => d.UsuarioId)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("FK_Ventas_Usuarios");
        });

        modelBuilder.Entity<DetalleVentas>(entity =>
        {
            entity.HasKey(e => e.DetalleVentaId).HasName("PK_DetalleVentas");
            entity.ToTable("DetalleVentas", "pos");

            entity.Property(e => e.CodigoProducto).HasMaxLength(50).IsUnicode(false);
            entity.Property(e => e.Cantidad).HasColumnType("decimal(12, 3)");
            entity.Property(e => e.CostoUnitarioHistorico).HasColumnType("decimal(12, 2)");
            entity.Property(e => e.PrecioUnitarioCobrado).HasColumnType("decimal(12, 2)");
            entity.Property(e => e.DescuentoRapidoItem).HasColumnType("decimal(12, 2)").HasDefaultValue(0.00m, "DF_DetVen_DescRap");
            entity.Property(e => e.DescuentoPromoItem).HasColumnType("decimal(12, 2)").HasDefaultValue(0.00m, "DF_DetVen_DescPromo");
            entity.Property(e => e.EsProductoRegalo).HasDefaultValue(false, "DF_DetVen_Regalo");
            entity.Property(e => e.SubtotalNeto).HasColumnType("decimal(14, 2)")
                .HasComputedColumnSql("(CONVERT([decimal](14,2),([Cantidad]*[PrecioUnitarioCobrado]-[DescuentoRapidoItem])-[DescuentoPromoItem]))", stored: true);

            entity.HasOne(d => d.Venta).WithMany(p => p.DetalleVentas)
                .HasForeignKey(d => d.VentaId)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("FK_DetVen_Ventas");

            entity.HasOne(d => d.CodigoProductoNavigation).WithMany(p => p.DetalleVentas)
                .HasForeignKey(d => d.CodigoProducto)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("FK_DetVen_Productos");
        });

        modelBuilder.Entity<PagosVenta>(entity =>
        {
            entity.HasKey(e => e.PagoVentaId).HasName("PK_PagosVenta");
            entity.ToTable("PagosVenta", "pos");

            entity.Property(e => e.MetodoPagoCodigo).HasMaxLength(20).IsUnicode(false);
            entity.Property(e => e.MontoAplicado).HasColumnType("decimal(12, 2)");
            entity.Property(e => e.MontoRecibido).HasColumnType("decimal(12, 2)");
            entity.Property(e => e.CambioEntregado).HasColumnType("decimal(12, 2)").HasDefaultValue(0.00m, "DF_PagVen_Cambio");
            entity.Property(e => e.ReferenciaExterna).HasMaxLength(100).IsUnicode(false);
            entity.Property(e => e.FechaPagoUtc).HasPrecision(0).HasDefaultValueSql("(sysutcdatetime())", "DF_PagVen_Fecha");

            entity.HasOne(d => d.Venta).WithMany(p => p.PagosVenta)
                .HasForeignKey(d => d.VentaId)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("FK_PagVen_Ventas");

            entity.HasOne(d => d.MetodoPagoCodigoNavigation).WithMany(p => p.PagosVenta)
                .HasForeignKey(d => d.MetodoPagoCodigo)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("FK_PagVen_Metodo");
        });

        modelBuilder.Entity<Clientes>(entity =>
        {
            entity.HasKey(e => e.ClienteId).HasName("PK_Clientes");
            entity.ToTable("Clientes", "pos");

            entity.HasIndex(e => e.SyncId, "UQ_Clientes_SyncId").IsUnique();

            entity.Property(e => e.SyncId).HasDefaultValueSql("(newsequentialid())", "DF_Clientes_SyncId");
            entity.Property(e => e.NombreCompleto).HasMaxLength(120);
            entity.Property(e => e.TelefonoContacto).HasMaxLength(20).IsUnicode(false);
            entity.Property(e => e.Notas).HasMaxLength(250);
            entity.Property(e => e.FechaCreacionUtc).HasPrecision(0).HasDefaultValueSql("(sysutcdatetime())", "DF_Clientes_Creado");

            entity.HasOne(d => d.Negocio).WithMany(p => p.Clientes)
                .HasForeignKey(d => d.NegocioId)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("FK_Clientes_Negocios");
        });

        modelBuilder.Entity<PedidosClientes>(entity =>
        {
            entity.HasKey(e => e.PedidoClienteId).HasName("PK_PedidosClientes");
            entity.ToTable("PedidosClientes", "pos");

            entity.HasIndex(e => e.SyncId, "UQ_PedCli_SyncId").IsUnique();
            entity.HasIndex(e => new { e.SucursalId, e.FolioPedido }, "UQ_PedCli_SucursalFolio").IsUnique();
            entity.HasIndex(e => new { e.SucursalId, e.Estado, e.FechaEstimadaEntrega }, "IX_PedidosClientes_SucursalEstadoFecha");

            entity.Property(e => e.SyncId).HasDefaultValueSql("(newsequentialid())", "DF_PedCli_SyncId");
            entity.Property(e => e.FolioPedido).HasMaxLength(30).IsUnicode(false);
            entity.Property(e => e.SubtotalBruto).HasColumnType("decimal(12, 2)");
            entity.Property(e => e.DescuentoRapidoGlobal).HasColumnType("decimal(12, 2)").HasDefaultValue(0.00m, "DF_PedCli_DescRap");
            entity.Property(e => e.DescuentoPromociones).HasColumnType("decimal(12, 2)").HasDefaultValue(0.00m, "DF_PedCli_DescPromo");
            entity.Property(e => e.TotalPedido).HasColumnType("decimal(14, 2)")
                .HasComputedColumnSql("(([SubtotalBruto]-[DescuentoRapidoGlobal])-[DescuentoPromociones])", stored: true);
            entity.Property(e => e.FechaCreacionUtc).HasPrecision(0).HasDefaultValueSql("(sysutcdatetime())", "DF_PedCli_FecCre");
            entity.Property(e => e.FechaEntregaRealUtc).HasPrecision(0);
            entity.Property(e => e.Estado).HasMaxLength(25).IsUnicode(false).HasDefaultValue("PENDIENTE", "DF_PedCli_Estado");
            entity.Property(e => e.Observaciones).HasMaxLength(300);

            entity.HasOne(d => d.Sucursal).WithMany(p => p.PedidosClientes)
                .HasForeignKey(d => d.SucursalId)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("FK_PedCli_Sucursales");

            entity.HasOne(d => d.Cliente).WithMany(p => p.PedidosClientes)
                .HasForeignKey(d => d.ClienteId)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("FK_PedCli_Clientes");

            entity.HasOne(d => d.UsuarioRegistro).WithMany(p => p.PedidosClientesUsuarioRegistro)
                .HasForeignKey(d => d.UsuarioRegistroId)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("FK_PedCli_UsrReg");

            entity.HasOne(d => d.UsuarioEntrega).WithMany(p => p.PedidosClientesUsuarioEntrega)
                .HasForeignKey(d => d.UsuarioEntregaId)
                .HasConstraintName("FK_PedCli_UsrEnt");
        });

        modelBuilder.Entity<DetallePedidosClientes>(entity =>
        {
            entity.HasKey(e => e.DetallePedidoId).HasName("PK_DetallePedidosClientes");
            entity.ToTable("DetallePedidosClientes", "pos");

            entity.Property(e => e.CodigoProducto).HasMaxLength(50).IsUnicode(false);
            entity.Property(e => e.Cantidad).HasColumnType("decimal(12, 3)");
            entity.Property(e => e.CostoUnitarioHistorico).HasColumnType("decimal(12, 2)");
            entity.Property(e => e.PrecioUnitarioCobrado).HasColumnType("decimal(12, 2)");
            entity.Property(e => e.DescuentoRapidoItem).HasColumnType("decimal(12, 2)").HasDefaultValue(0.00m, "DF_DetPed_DescRap");
            entity.Property(e => e.DescuentoPromoItem).HasColumnType("decimal(12, 2)").HasDefaultValue(0.00m, "DF_DetPed_DescPromo");
            entity.Property(e => e.SubtotalNeto).HasColumnType("decimal(14, 2)")
                .HasComputedColumnSql("(CONVERT([decimal](14,2),([Cantidad]*[PrecioUnitarioCobrado]-[DescuentoRapidoItem])-[DescuentoPromoItem]))", stored: true);

            entity.HasOne(d => d.PedidoCliente).WithMany(p => p.DetallePedidosClientes)
                .HasForeignKey(d => d.PedidoClienteId)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("FK_DetPed_Pedido");

            entity.HasOne(d => d.CodigoProductoNavigation).WithMany(p => p.DetallePedidosClientes)
                .HasForeignKey(d => d.CodigoProducto)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("FK_DetPed_Producto");
        });

        modelBuilder.Entity<AbonosPedidoCliente>(entity =>
        {
            entity.HasKey(e => e.AbonoPedidoId).HasName("PK_AbonosPedidoCliente");
            entity.ToTable("AbonosPedidoCliente", "pos");

            entity.Property(e => e.MetodoPagoCodigo).HasMaxLength(20).IsUnicode(false);
            entity.Property(e => e.TipoAbono).HasMaxLength(15).IsUnicode(false);
            entity.Property(e => e.MontoAbonado).HasColumnType("decimal(12, 2)");
            entity.Property(e => e.MontoRecibido).HasColumnType("decimal(12, 2)");
            entity.Property(e => e.CambioEntregado).HasColumnType("decimal(12, 2)").HasDefaultValue(0.00m, "DF_Abono_Cambio");
            entity.Property(e => e.ReferenciaExterna).HasMaxLength(100).IsUnicode(false);
            entity.Property(e => e.FechaAbonoUtc).HasPrecision(0).HasDefaultValueSql("(sysutcdatetime())", "DF_Abono_Fecha");

            entity.HasOne(d => d.PedidoCliente).WithMany(p => p.AbonosPedidoCliente)
                .HasForeignKey(d => d.PedidoClienteId)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("FK_Abono_Pedido");

            entity.HasOne(d => d.Caja).WithMany(p => p.AbonosPedidoCliente)
                .HasForeignKey(d => d.CajaId)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("FK_Abono_Caja");

            entity.HasOne(d => d.CorteCaja).WithMany(p => p.AbonosPedidoCliente)
                .HasForeignKey(d => d.CorteCajaId)
                .HasConstraintName("FK_Abono_Corte");

            entity.HasOne(d => d.Usuario).WithMany(p => p.AbonosPedidoCliente)
                .HasForeignKey(d => d.UsuarioId)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("FK_Abono_Usuario");

            entity.HasOne(d => d.MetodoPagoCodigoNavigation).WithMany(p => p.AbonosPedidoCliente)
                .HasForeignKey(d => d.MetodoPagoCodigo)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("FK_Abono_Metodo");
        });

        modelBuilder.Entity<Devoluciones>(entity =>
        {
            entity.HasKey(e => e.DevolucionId).HasName("PK_Devoluciones");
            entity.ToTable("Devoluciones", "pos");

            entity.HasIndex(e => e.SyncId, "UQ_Dev_SyncId").IsUnique();

            entity.Property(e => e.SyncId).HasDefaultValueSql("(newsequentialid())", "DF_Dev_SyncId");
            entity.Property(e => e.TipoDevolucion).HasMaxLength(20).IsUnicode(false);
            entity.Property(e => e.MontoReembolsado).HasColumnType("decimal(12, 2)");
            entity.Property(e => e.AfectaCajaEfectivo).HasDefaultValue(true, "DF_Dev_Caja");
            entity.Property(e => e.Motivo).HasMaxLength(250);
            entity.Property(e => e.FechaDevolucionUtc).HasPrecision(0).HasDefaultValueSql("(sysutcdatetime())", "DF_Dev_Fecha");

            entity.HasOne(d => d.Sucursal).WithMany(p => p.Devoluciones)
                .HasForeignKey(d => d.SucursalId)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("FK_Dev_Sucursales");

            entity.HasOne(d => d.Caja).WithMany(p => p.Devoluciones)
                .HasForeignKey(d => d.CajaId)
                .HasConstraintName("FK_Dev_Caja");

            entity.HasOne(d => d.CorteCaja).WithMany(p => p.Devoluciones)
                .HasForeignKey(d => d.CorteCajaId)
                .HasConstraintName("FK_Dev_Corte");

            entity.HasOne(d => d.Usuario).WithMany(p => p.Devoluciones)
                .HasForeignKey(d => d.UsuarioId)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("FK_Dev_Usuario");

            entity.HasOne(d => d.Venta).WithMany(p => p.Devoluciones)
                .HasForeignKey(d => d.VentaId)
                .HasConstraintName("FK_Dev_Venta");

            entity.HasOne(d => d.PedidoCliente).WithMany(p => p.Devoluciones)
                .HasForeignKey(d => d.PedidoClienteId)
                .HasConstraintName("FK_Dev_Pedido");

            entity.HasOne(d => d.Compra).WithMany(p => p.Devoluciones)
                .HasForeignKey(d => d.CompraId)
                .HasConstraintName("FK_Dev_Compra");
        });

        modelBuilder.Entity<DetalleDevoluciones>(entity =>
        {
            entity.HasKey(e => e.DetalleDevolucionId).HasName("PK_DetalleDevoluciones");
            entity.ToTable("DetalleDevoluciones", "pos");

            entity.Property(e => e.CodigoProducto).HasMaxLength(50).IsUnicode(false);
            entity.Property(e => e.Cantidad).HasColumnType("decimal(12, 3)");
            entity.Property(e => e.MontoUnitario).HasColumnType("decimal(12, 2)");
            entity.Property(e => e.ReingresaInventario).HasDefaultValue(true, "DF_DetDev_Reingresa");
            entity.Property(e => e.Subtotal).HasColumnType("decimal(14, 2)")
                .HasComputedColumnSql("(CONVERT([decimal](14,2),[Cantidad]*[MontoUnitario]))", stored: true);

            entity.HasOne(d => d.Devolucion).WithMany(p => p.DetalleDevoluciones)
                .HasForeignKey(d => d.DevolucionId)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("FK_DetDev_Devolucion");

            entity.HasOne(d => d.CodigoProductoNavigation).WithMany(p => p.DetalleDevoluciones)
                .HasForeignKey(d => d.CodigoProducto)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("FK_DetDev_Producto");
        });

        // ====================================================================
        // 6. ESQUEMA [mp]
        // ====================================================================

        modelBuilder.Entity<OAuthSesiones>(entity =>
        {
            entity.HasKey(e => e.StateToken).HasName("PK_MpOAuthSesiones");
            entity.ToTable("OAuthSesiones", "mp");

            entity.HasIndex(e => e.SessionId, "UQ_MpOAuthSesiones_SessionId").IsUnique();

            entity.Property(e => e.StateToken).HasMaxLength(64).IsUnicode(false).IsFixedLength();
            entity.Property(e => e.SessionId).HasDefaultValueSql("(newsequentialid())", "DF_MpOAuth_SessionId");
            entity.Property(e => e.RedirectUri).HasMaxLength(500).HasDefaultValue("", "DF_MpOAuth_RedirectUri");
            entity.Property(e => e.AlgoritmoCifrado).HasMaxLength(30).IsUnicode(false).HasDefaultValue("AES256-GCM", "DF_MpOAuth_Alg");
            entity.Property(e => e.KeyVersion).HasMaxLength(40).IsUnicode(false).HasDefaultValue("v1", "DF_MpOAuth_KeyVer");
            entity.Property(e => e.EquipoOrigen).HasMaxLength(100);
            entity.Property(e => e.CodigoError).HasMaxLength(60).IsUnicode(false);
            entity.Property(e => e.MensajeError).HasMaxLength(300);
            entity.Property(e => e.Estado).HasMaxLength(15).IsUnicode(false).HasDefaultValue("PENDIENTE", "DF_MpOAuth_Estado");
            entity.Property(e => e.FechaCreacionUtc).HasPrecision(0).HasDefaultValueSql("(sysutcdatetime())", "DF_MpOAuth_Cre");
            entity.Property(e => e.FechaExpiracionUtc).HasPrecision(0);
            entity.Property(e => e.FechaCompletadoUtc).HasPrecision(0);

            entity.HasOne(d => d.Negocio).WithMany(p => p.OAuthSesiones)
                .HasForeignKey(d => d.NegocioId)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("FK_MpOAuth_Negocio");

            entity.HasOne(d => d.Sucursal).WithMany(p => p.OAuthSesiones)
                .HasForeignKey(d => d.SucursalId)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("FK_MpOAuth_Sucursal");

            entity.HasOne(d => d.Usuario).WithMany(p => p.OAuthSesiones)
                .HasForeignKey(d => d.UsuarioId)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("FK_MpOAuth_Usuario");
        });

        modelBuilder.Entity<CuentasVinculadas>(entity =>
        {
            entity.HasKey(e => e.MpUserId).HasName("PK_MpCuentasVinculadas");
            entity.ToTable("CuentasVinculadas", "mp");

            entity.HasIndex(e => e.NegocioId, "UX_MpCuentasVinculadas_UnaActivaPorNegocio")
                .IsUnique()
                .HasFilter("([EstadoVinculacion]='ACTIVA')");

            entity.Property(e => e.MpUserId).ValueGeneratedNever();
            entity.Property(e => e.CorreoCuentaMp).HasMaxLength(150);
            entity.Property(e => e.NombreTitularMp).HasMaxLength(150);
            entity.Property(e => e.SiteId).HasMaxLength(10).IsUnicode(false);
            entity.Property(e => e.PublicKey).HasMaxLength(120).IsUnicode(false);
            entity.Property(e => e.LiveMode).HasDefaultValue(false, "DF_MpCta_LiveMode");
            entity.Property(e => e.AlgoritmoCifrado).HasMaxLength(30).IsUnicode(false).HasDefaultValue("AES256-GCM", "DF_MpCta_Alg");
            entity.Property(e => e.KeyVersion).HasMaxLength(40).IsUnicode(false).HasDefaultValue("v1", "DF_MpCta_KeyVer");
            entity.Property(e => e.TokenExpiraEnUtc).HasPrecision(0);
            entity.Property(e => e.RefreshTokenExpiraEnUtc).HasPrecision(0);
            entity.Property(e => e.ScopeAutorizado).HasMaxLength(250);
            entity.Property(e => e.EstadoVinculacion).HasMaxLength(30).IsUnicode(false).HasDefaultValue("ACTIVA", "DF_MpCta_Estado");
            entity.Property(e => e.FechaAutorizacionUtc).HasPrecision(0).HasDefaultValueSql("(sysutcdatetime())", "DF_MpCta_FecAut");
            entity.Property(e => e.UltimoRefreshUtc).HasPrecision(0);
            entity.Property(e => e.FechaRevocacionUtc).HasPrecision(0);
            entity.Property(e => e.IntentosRefreshFallidos).HasDefaultValue((byte)0, "DF_MpCta_RefFail");
            entity.Property(e => e.UltimoErrorRefresh).HasMaxLength(300);
            entity.Property(e => e.FechaVinculacionUtc).HasPrecision(0).HasDefaultValueSql("(sysutcdatetime())", "DF_MpCta_Fecha");

            entity.HasOne(d => d.Negocio).WithMany(p => p.CuentasVinculadas)
                .HasForeignKey(d => d.NegocioId)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("FK_MpCta_Negocio");

            entity.HasOne(d => d.VinculadoPorUsuario).WithMany(p => p.CuentasVinculadas)
                .HasForeignKey(d => d.VinculadoPorUsuarioId)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("FK_MpCta_Usuario");
        });

        modelBuilder.Entity<SucursalesMp>(entity =>
        {
            entity.HasKey(e => e.StoreIdMp).HasName("PK_MpSucursalesMp");
            entity.ToTable("SucursalesMp", "mp");

            entity.HasIndex(e => new { e.MpUserId, e.ExternalStoreId }, "UQ_MpStore_CuentaExternal").IsUnique();
            entity.HasIndex(e => new { e.MpUserId, e.SucursalId }, "UQ_MpStore_CuentaSucursal").IsUnique();

            entity.Property(e => e.StoreIdMp).HasMaxLength(64).IsUnicode(false);
            entity.Property(e => e.ExternalStoreId).HasMaxLength(64).IsUnicode(false);
            entity.Property(e => e.NombreStoreMp).HasMaxLength(120);
            entity.Property(e => e.Activo).HasDefaultValue(true, "DF_MpStore_Activo");
            entity.Property(e => e.FechaCreacionUtc).HasPrecision(0).HasDefaultValueSql("(sysutcdatetime())", "DF_MpStore_Cre");
            entity.Property(e => e.FechaActualizacionUtc).HasPrecision(0).HasDefaultValueSql("(sysutcdatetime())", "DF_MpStore_Act");

            entity.HasOne(d => d.MpUser).WithMany(p => p.SucursalesMp)
                .HasForeignKey(d => d.MpUserId)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("FK_MpStore_Cuenta");

            entity.HasOne(d => d.Sucursal).WithMany(p => p.SucursalesMp)
                .HasForeignKey(d => d.SucursalId)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("FK_MpStore_Sucursal");
        });

        modelBuilder.Entity<CajasPosMp>(entity =>
        {
            entity.HasKey(e => e.PosIdMp).HasName("PK_MpCajasPosMp");
            entity.ToTable("CajasPosMp", "mp");

            entity.HasIndex(e => new { e.StoreIdMp, e.ExternalPosId }, "UQ_MpPos_StoreExternal").IsUnique();
            entity.HasIndex(e => new { e.StoreIdMp, e.CajaId }, "UQ_MpPos_StoreCaja").IsUnique();

            entity.Property(e => e.PosIdMp).HasMaxLength(64).IsUnicode(false);
            entity.Property(e => e.StoreIdMp).HasMaxLength(64).IsUnicode(false);
            entity.Property(e => e.ExternalPosId).HasMaxLength(64).IsUnicode(false);
            entity.Property(e => e.NombrePosMp).HasMaxLength(120);
            entity.Property(e => e.FixedAmount).HasDefaultValue(false, "DF_MpPos_Fixed");
            entity.Property(e => e.QrData).HasMaxLength(500);
            entity.Property(e => e.QrImageUrl).HasMaxLength(500);
            entity.Property(e => e.Activo).HasDefaultValue(true, "DF_MpPos_Activo");
            entity.Property(e => e.FechaCreacionUtc).HasPrecision(0).HasDefaultValueSql("(sysutcdatetime())", "DF_MpPos_Cre");
            entity.Property(e => e.FechaActualizacionUtc).HasPrecision(0).HasDefaultValueSql("(sysutcdatetime())", "DF_MpPos_Act");

            entity.HasOne(d => d.StoreIdMpNavigation).WithMany(p => p.CajasPosMp)
                .HasForeignKey(d => d.StoreIdMp)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("FK_MpPos_Store");

            entity.HasOne(d => d.Caja).WithMany(p => p.CajasPosMp)
                .HasForeignKey(d => d.CajaId)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("FK_MpPos_Caja");
        });

        modelBuilder.Entity<TerminalesPoint>(entity =>
        {
            entity.HasKey(e => e.DeviceId).HasName("PK_MpTerminalesPoint");
            entity.ToTable("TerminalesPoint", "mp");

            entity.HasIndex(e => e.CajaId, "UX_MpTerminalesPoint_UnaActivaPorCaja")
                .IsUnique()
                .HasFilter("([CajaId] IS NOT NULL AND [Activo]=(1))");

            entity.Property(e => e.DeviceId).HasMaxLength(100).IsUnicode(false);
            entity.Property(e => e.AliasTerminal).HasMaxLength(80);
            entity.Property(e => e.ModoOperacion).HasMaxLength(15).IsUnicode(false).HasDefaultValue("PDV", "DF_MpTerm_Modo");
            entity.Property(e => e.StoreIdMp).HasMaxLength(64).IsUnicode(false);
            entity.Property(e => e.PosIdMp).HasMaxLength(64).IsUnicode(false);
            entity.Property(e => e.ExternalId).HasMaxLength(64).IsUnicode(false);
            entity.Property(e => e.NumeroSerie).HasMaxLength(80).IsUnicode(false);
            entity.Property(e => e.ModeloDispositivo).HasMaxLength(60).IsUnicode(false);
            entity.Property(e => e.EstadoOnboarding).HasMaxLength(25).IsUnicode(false).HasDefaultValue("PENDIENTE_APP_MP", "DF_MpTerm_Onb");
            entity.Property(e => e.Activo).HasDefaultValue(true, "DF_MpTerm_Act");
            entity.Property(e => e.FechaVinculacionUtc).HasPrecision(0).HasDefaultValueSql("(sysutcdatetime())", "DF_MpTerm_FecVinc");
            entity.Property(e => e.UltimaVerificacionUtc).HasPrecision(0).HasDefaultValueSql("(sysutcdatetime())", "DF_MpTerm_Verif");

            entity.HasOne(d => d.MpUser).WithMany(p => p.TerminalesPoint)
                .HasForeignKey(d => d.MpUserId)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("FK_MpTerm_Cuenta");

            entity.HasOne(d => d.Sucursal).WithMany(p => p.TerminalesPoint)
                .HasForeignKey(d => d.SucursalId)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("FK_MpTerm_Sucursal");

            entity.HasOne(d => d.Caja).WithMany(p => p.TerminalesPoint)
                .HasForeignKey(d => d.CajaId)
                .HasConstraintName("FK_MpTerm_Caja");

            entity.HasOne(d => d.PosIdMpNavigation).WithMany(p => p.TerminalesPoint)
                .HasForeignKey(d => d.PosIdMp)
                .HasConstraintName("FK_MpTerm_PosMp");
        });

        modelBuilder.Entity<IntencionesPago>(entity =>
        {
            entity.HasKey(e => e.IntencionPagoId).HasName("PK_MpIntencionesPago");
            entity.ToTable("IntencionesPago", "mp");

            entity.HasIndex(e => e.MpPaymentIntentId, "UX_MpIntencionesPago_MpIntentId")
                .IsUnique()
                .HasFilter("([MpPaymentIntentId] IS NOT NULL)");

            entity.HasIndex(e => e.MpOrderId, "UX_MpIntencionesPago_MpOrderId")
                .IsUnique()
                .HasFilter("([MpOrderId] IS NOT NULL)");

            entity.Property(e => e.IntencionPagoId).HasDefaultValueSql("(newsequentialid())", "DF_MpInt_Id");
            entity.Property(e => e.DeviceId).HasMaxLength(100).IsUnicode(false);
            entity.Property(e => e.OrigenTipo).HasMaxLength(15).IsUnicode(false);
            entity.Property(e => e.MpPaymentIntentId).HasMaxLength(80).IsUnicode(false);
            entity.Property(e => e.MpOrderId).HasMaxLength(80).IsUnicode(false);
            entity.Property(e => e.MpOrderPaymentId).HasMaxLength(80).IsUnicode(false);
            entity.Property(e => e.ApiVersion).HasMaxLength(20).IsUnicode(false).HasDefaultValue("ORDERS_V1", "DF_MpInt_ApiVer");
            entity.Property(e => e.Monto).HasColumnType("decimal(12, 2)");
            entity.Property(e => e.Estado).HasMaxLength(20).IsUnicode(false).HasDefaultValue("CREADA", "DF_MpInt_Estado");
            entity.Property(e => e.TipoTarjeta).HasMaxLength(20).IsUnicode(false);
            entity.Property(e => e.Ultimos4Digitos).HasMaxLength(4).IsUnicode(false).IsFixedLength();
            entity.Property(e => e.CodigoError).HasMaxLength(60).IsUnicode(false);
            entity.Property(e => e.MensajeError).HasMaxLength(400);
            entity.Property(e => e.FechaCreacionUtc).HasPrecision(3).HasDefaultValueSql("(sysutcdatetime())", "DF_MpInt_Cre");
            entity.Property(e => e.FechaActualizacionUtc).HasPrecision(3).HasDefaultValueSql("(sysutcdatetime())", "DF_MpInt_Act");

            entity.HasOne(d => d.Device).WithMany(p => p.IntencionesPago)
                .HasForeignKey(d => d.DeviceId)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("FK_MpInt_Terminal");

            entity.HasOne(d => d.Usuario).WithMany(p => p.IntencionesPago)
                .HasForeignKey(d => d.UsuarioId)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("FK_MpInt_Usuario");

            entity.HasOne(d => d.PagoVenta).WithMany(p => p.IntencionesPago)
                .HasForeignKey(d => d.PagoVentaId)
                .HasConstraintName("FK_MpInt_PagoVenta");

            entity.HasOne(d => d.AbonoPedido).WithMany(p => p.IntencionesPago)
                .HasForeignKey(d => d.AbonoPedidoId)
                .HasConstraintName("FK_MpInt_AbonoPedido");
        });

        modelBuilder.Entity<AuditoriaEventos>(entity =>
        {
            entity.HasKey(e => e.AuditoriaEventoId).HasName("PK_MpAuditoriaEventos");
            entity.ToTable("AuditoriaEventos", "mp");

            entity.HasIndex(e => new { e.NegocioId, e.FechaEventoUtc }, "IX_MpAuditoriaEventos_NegocioFecha")
                .IsDescending(false, true);

            entity.Property(e => e.CorrelationId).HasDefaultValueSql("(newsequentialid())", "DF_MpAud_Corr");
            entity.Property(e => e.DeviceId).HasMaxLength(100).IsUnicode(false);
            entity.Property(e => e.TipoEvento).HasMaxLength(40).IsUnicode(false);
            entity.Property(e => e.Resultado).HasMaxLength(15).IsUnicode(false);
            entity.Property(e => e.CodigoError).HasMaxLength(60).IsUnicode(false);
            entity.Property(e => e.DetalleJson).HasMaxLength(1000);
            entity.Property(e => e.EquipoOIp).HasMaxLength(100);
            entity.Property(e => e.FechaEventoUtc).HasPrecision(3).HasDefaultValueSql("(sysutcdatetime())", "DF_MpAud_Fecha");

            entity.HasOne(d => d.Negocio).WithMany(p => p.AuditoriaEventos)
                .HasForeignKey(d => d.NegocioId)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("FK_MpAud_Negocio");

            entity.HasOne(d => d.Sucursal).WithMany(p => p.AuditoriaEventos)
                .HasForeignKey(d => d.SucursalId)
                .HasConstraintName("FK_MpAud_Sucursal");

            entity.HasOne(d => d.Usuario).WithMany(p => p.AuditoriaEventos)
                .HasForeignKey(d => d.UsuarioId)
                .HasConstraintName("FK_MpAud_Usuario");
        });

        // ====================================================================
        // 7. VISTAS DE NEGOCIO (Keyless / Solo lectura)
        // ====================================================================

        modelBuilder.Entity<VwPendienteCorteCaja>(entity =>
        {
            entity.HasNoKey();
            entity.ToView("vw_PendienteCorteCaja", "pos");

            entity.Property(e => e.NombreCaja).HasMaxLength(60);
            entity.Property(e => e.FechaInicioPeriodoUtc).HasPrecision(0);
            entity.Property(e => e.TotalVentasEfectivo).HasColumnType("decimal(12, 2)");
            entity.Property(e => e.TotalVentasTarjetaMp).HasColumnType("decimal(12, 2)");
            entity.Property(e => e.TotalVentasTransf).HasColumnType("decimal(12, 2)");
            entity.Property(e => e.TotalIngresosExtra).HasColumnType("decimal(12, 2)");
            entity.Property(e => e.TotalGastosOperativos).HasColumnType("decimal(12, 2)");
            entity.Property(e => e.TotalRetirosCaja).HasColumnType("decimal(12, 2)");
            entity.Property(e => e.TotalDevolucionesEf).HasColumnType("decimal(12, 2)");
            entity.Property(e => e.TotalComprasCaja).HasColumnType("decimal(12, 2)");
            entity.Property(e => e.EfectivoEsperado).HasColumnType("decimal(12, 2)");
        });

        modelBuilder.Entity<VwCortesCajaResumen>(entity =>
        {
            entity.HasNoKey();
            entity.ToView("vw_CortesCajaResumen", "pos");

            entity.Property(e => e.NombreCaja).HasMaxLength(60);
            entity.Property(e => e.UsuarioCierreNombre).HasMaxLength(80);
            entity.Property(e => e.FechaInicioPeriodoUtc).HasPrecision(0);
            entity.Property(e => e.FechaCierreUtc).HasPrecision(0);
            entity.Property(e => e.TotalVentasEfectivo).HasColumnType("decimal(12, 2)");
            entity.Property(e => e.TotalVentasTarjetaMp).HasColumnType("decimal(12, 2)");
            entity.Property(e => e.TotalVentasTransf).HasColumnType("decimal(12, 2)");
            entity.Property(e => e.TotalIngresosExtra).HasColumnType("decimal(12, 2)");
            entity.Property(e => e.TotalGastosOperativos).HasColumnType("decimal(12, 2)");
            entity.Property(e => e.TotalRetirosCaja).HasColumnType("decimal(12, 2)");
            entity.Property(e => e.TotalDevolucionesEf).HasColumnType("decimal(12, 2)");
            entity.Property(e => e.EfectivoEsperado).HasColumnType("decimal(12, 2)");
            entity.Property(e => e.EfectivoContado).HasColumnType("decimal(12, 2)");
            entity.Property(e => e.DiferenciaCierre).HasColumnType("decimal(13, 2)");
            entity.Property(e => e.ObservacionesCierre).HasMaxLength(300);
        });

        modelBuilder.Entity<VwPedidosClientesResumen>(entity =>
        {
            entity.HasNoKey();
            entity.ToView("vw_PedidosClientesResumen", "pos");

            entity.Property(e => e.FolioPedido).HasMaxLength(30).IsUnicode(false);
            entity.Property(e => e.ClienteNombre).HasMaxLength(120);
            entity.Property(e => e.ClienteTelefono).HasMaxLength(20).IsUnicode(false);
            entity.Property(e => e.TotalPedido).HasColumnType("decimal(14, 2)");
            entity.Property(e => e.TotalAbonado).HasColumnType("decimal(38, 2)");
            entity.Property(e => e.SaldoPendiente).HasColumnType("decimal(38, 2)");
            entity.Property(e => e.FechaCreacionUtc).HasPrecision(0);
            entity.Property(e => e.FechaEntregaRealUtc).HasPrecision(0);
            entity.Property(e => e.Estado).HasMaxLength(25).IsUnicode(false);
        });

        modelBuilder.Entity<VwReporteVentasSeparado>(entity =>
        {
            entity.HasNoKey();
            entity.ToView("vw_ReporteVentasSeparado", "pos");

            entity.Property(e => e.ModalidadVenta).HasMaxLength(15).IsUnicode(false);
            entity.Property(e => e.Folio).HasMaxLength(30).IsUnicode(false);
            entity.Property(e => e.Estado).HasMaxLength(25).IsUnicode(false);
            entity.Property(e => e.IngresoVenta).HasColumnType("decimal(38, 2)");
            entity.Property(e => e.CostoTotal).HasColumnType("decimal(38, 5)");
            entity.Property(e => e.GananciaBruta).HasColumnType("decimal(38, 5)");
        });

        modelBuilder.Entity<VwGastosRecurrentesPendientes>(entity =>
        {
            entity.HasNoKey();
            entity.ToView("vw_GastosRecurrentesPendientes", "pos");

            entity.Property(e => e.CategoriaNombre).HasMaxLength(80);
            entity.Property(e => e.ConceptoBase).HasMaxLength(200);
            entity.Property(e => e.MontoEstimado).HasColumnType("decimal(12, 2)");
            entity.Property(e => e.Frecuencia).HasMaxLength(15).IsUnicode(false);
            entity.Property(e => e.UltimaFechaPagoUtc).HasPrecision(3);
            entity.Property(e => e.EstadoAlerta).HasMaxLength(7).IsUnicode(false);
        });

        modelBuilder.Entity<VwAlertasStockBajo>(entity =>
        {
            entity.HasNoKey();
            entity.ToView("vw_AlertasStockBajo", "inv");

            entity.Property(e => e.CodigoProducto).HasMaxLength(50).IsUnicode(false);
            entity.Property(e => e.ProductoNombre).HasMaxLength(150);
            entity.Property(e => e.DepartamentoNombre).HasMaxLength(80);
            entity.Property(e => e.StockActual).HasColumnType("decimal(12, 3)");
            entity.Property(e => e.StockReservado).HasColumnType("decimal(12, 3)");
            entity.Property(e => e.StockDisponible).HasColumnType("decimal(13, 3)");
            entity.Property(e => e.StockMinimo).HasColumnType("decimal(12, 3)");
            entity.Property(e => e.NivelAlerta).HasMaxLength(10).IsUnicode(false);
        });

        OnModelCreatingPartial(modelBuilder);
    }

    partial void OnModelCreatingPartial(ModelBuilder modelBuilder);
}
