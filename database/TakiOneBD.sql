/* ============================================================================
   BASE DE DATOS: TakiOneBD (Versión Final Consolidada)
   MOTOR:         Microsoft SQL Server (2019 / 2022 / Express / LocalDB)
   ENFOQUE:       EF Core (.NET 10) Database-First | Normalización 3FN
   ESQUEMAS:      core | inv | promo | prov | pos | mp
   ============================================================================ */

IF DB_ID(N'TakiOneBD') IS NULL
BEGIN
    CREATE DATABASE [TakiOneBD];
END
GO

USE [TakiOneBD];
GO

SET ANSI_NULLS ON;
SET QUOTED_IDENTIFIER ON;
GO

/* ============================================================================
   0. ESQUEMAS MODULARES (Aislamiento por dominio)
   ============================================================================ */
IF NOT EXISTS (SELECT 1 FROM sys.schemas WHERE name = N'core')  EXEC(N'CREATE SCHEMA [core];');
IF NOT EXISTS (SELECT 1 FROM sys.schemas WHERE name = N'inv')   EXEC(N'CREATE SCHEMA [inv];');
IF NOT EXISTS (SELECT 1 FROM sys.schemas WHERE name = N'promo') EXEC(N'CREATE SCHEMA [promo];');
IF NOT EXISTS (SELECT 1 FROM sys.schemas WHERE name = N'prov')  EXEC(N'CREATE SCHEMA [prov];');
IF NOT EXISTS (SELECT 1 FROM sys.schemas WHERE name = N'pos')   EXEC(N'CREATE SCHEMA [pos];');
IF NOT EXISTS (SELECT 1 FROM sys.schemas WHERE name = N'mp')    EXEC(N'CREATE SCHEMA [mp];');
GO

/* ============================================================================
   1. ESQUEMA [core]: Negocio, Sucursales, Cajas, Seguridad y Licencias
   ============================================================================ */

-- 1.1 Catálogo de Roles (PK Natural)
CREATE TABLE [core].[Roles] (
    [RolCodigo]   VARCHAR(20)   NOT NULL,
    [Nombre]      NVARCHAR(50)  NOT NULL,
    [Descripcion] NVARCHAR(200) NULL,
    CONSTRAINT [PK_Roles] PRIMARY KEY CLUSTERED ([RolCodigo]),
    CONSTRAINT [CK_Roles_Codigo] CHECK ([RolCodigo] IN ('ADMIN', 'VENDEDOR'))
);
GO

-- 1.2 Negocio / Tenant (First-time setup + parámetros globales)
CREATE TABLE [core].[Negocios] (
    [NegocioId]                    INT              IDENTITY(1,1) NOT NULL,
    [SyncId]                       UNIQUEIDENTIFIER NOT NULL CONSTRAINT [DF_Negocios_SyncId] DEFAULT (NEWSEQUENTIALID()),
    [NombreComercial]              NVARCHAR(120)    NOT NULL,
    [Giro]                         NVARCHAR(100)    NOT NULL,
    [Rfc]                          VARCHAR(13)      NULL,
    [MargenGananciaDefault]        DECIMAL(6,2)     NOT NULL CONSTRAINT [DF_Negocios_Margen] DEFAULT (30.00),
    [ConfiguracionInicialCompleta] BIT              NOT NULL CONSTRAINT [DF_Negocios_Init] DEFAULT (0),
    [Activo]                       BIT              NOT NULL CONSTRAINT [DF_Negocios_Activo] DEFAULT (1),
    [FechaCreacionUtc]             DATETIME2(0)     NOT NULL CONSTRAINT [DF_Negocios_Creado] DEFAULT (SYSUTCDATETIME()),
    [FechaActualizacionUtc]        DATETIME2(0)     NOT NULL CONSTRAINT [DF_Negocios_Actualizado] DEFAULT (SYSUTCDATETIME()),
    CONSTRAINT [PK_Negocios] PRIMARY KEY CLUSTERED ([NegocioId]),
    CONSTRAINT [UQ_Negocios_SyncId] UNIQUE ([SyncId]),
    CONSTRAINT [CK_Negocios_NombreNoVacio] CHECK (LEN(LTRIM(RTRIM([NombreComercial]))) >= 2),
    CONSTRAINT [CK_Negocios_Margen] CHECK ([MargenGananciaDefault] >= 0.00 AND [MargenGananciaDefault] <= 1000.00),
    CONSTRAINT [CK_Negocios_Rfc] CHECK ([Rfc] IS NULL OR LEN([Rfc]) IN (12, 13))
);
GO

-- 1.3 Sucursales (Soporte multisucursal y sincronización con app móvil)
CREATE TABLE [core].[Sucursales] (
    [SucursalId]            INT              IDENTITY(1,1) NOT NULL,
    [SyncId]                UNIQUEIDENTIFIER NOT NULL CONSTRAINT [DF_Sucursales_SyncId] DEFAULT (NEWSEQUENTIALID()),
    [NegocioId]             INT              NOT NULL,
    [CodigoSucursal]        VARCHAR(20)      NOT NULL,
    [Nombre]                NVARCHAR(100)    NOT NULL,
    [Direccion]             NVARCHAR(250)    NULL,
    [Telefono]              VARCHAR(20)      NULL,
    [MensajeTicketPie]      NVARCHAR(250)    NULL,
    [Activo]                BIT              NOT NULL CONSTRAINT [DF_Sucursales_Activo] DEFAULT (1),
    [FechaCreacionUtc]      DATETIME2(0)     NOT NULL CONSTRAINT [DF_Sucursales_Creado] DEFAULT (SYSUTCDATETIME()),
    [FechaActualizacionUtc] DATETIME2(0)     NOT NULL CONSTRAINT [DF_Sucursales_Actualizado] DEFAULT (SYSUTCDATETIME()),
    CONSTRAINT [PK_Sucursales] PRIMARY KEY CLUSTERED ([SucursalId]),
    CONSTRAINT [FK_Sucursales_Negocios] FOREIGN KEY ([NegocioId]) REFERENCES [core].[Negocios]([NegocioId]),
    CONSTRAINT [UQ_Sucursales_SyncId] UNIQUE ([SyncId]),
    CONSTRAINT [UQ_Sucursales_NegocioCodigo] UNIQUE ([NegocioId], [CodigoSucursal]),
    CONSTRAINT [CK_Sucursales_Nombre] CHECK (LEN(LTRIM(RTRIM([Nombre]))) >= 2)
);
GO

-- 1.4 Estaciones de Caja y configuración de hardware local (Impresión térmica y cajón)
CREATE TABLE [core].[Cajas] (
    [CajaId]                   INT              IDENTITY(1,1) NOT NULL,
    [SyncId]                   UNIQUEIDENTIFIER NOT NULL CONSTRAINT [DF_Cajas_SyncId] DEFAULT (NEWSEQUENTIALID()),
    [SucursalId]               INT              NOT NULL,
    [NombreCaja]               NVARCHAR(60)     NOT NULL,
    [NombreEquipoWindows]      NVARCHAR(100)    NULL,
    [ImpresoraNombre]          NVARCHAR(150)    NULL,
    [ImpresoraModo]            VARCHAR(15)      NOT NULL CONSTRAINT [DF_Cajas_ModoImp] DEFAULT ('SPOOLER'),
    [ImpresoraPuertoOIp]       NVARCHAR(100)    NULL,
    [AnchoPapelMm]             SMALLINT         NOT NULL CONSTRAINT [DF_Cajas_AnchoPapel] DEFAULT (80),
    [ComandoAbrirCajonHex]      VARCHAR(40)      NOT NULL CONSTRAINT [DF_Cajas_CajonHex] DEFAULT ('1B700019FA'),
    [ImprimirTicketAutomatico]  BIT              NOT NULL CONSTRAINT [DF_Cajas_AutoPrint] DEFAULT (1),
    [TecladoVirtualModo]        VARCHAR(20)      NOT NULL CONSTRAINT [DF_Cajas_TecladoModo] DEFAULT ('COMPLETO'),
    [MostrarPadNumericoPos]     BIT              NOT NULL CONSTRAINT [DF_Cajas_MostrarNumPad] DEFAULT (1),
    [MostrarCuadriculaRapidaPos] BIT             NOT NULL CONSTRAINT [DF_Cajas_MostrarGrid] DEFAULT (1),
    [ColumnasCuadriculaPos]     TINYINT          NOT NULL CONSTRAINT [DF_Cajas_ColsGrid] DEFAULT (4),
    [Activo]                    BIT              NOT NULL CONSTRAINT [DF_Cajas_Activo] DEFAULT (1),
    CONSTRAINT [PK_Cajas] PRIMARY KEY CLUSTERED ([CajaId]),
    CONSTRAINT [FK_Cajas_Sucursales] FOREIGN KEY ([SucursalId]) REFERENCES [core].[Sucursales]([SucursalId]),
    CONSTRAINT [UQ_Cajas_SyncId] UNIQUE ([SyncId]),
    CONSTRAINT [UQ_Cajas_SucursalNombre] UNIQUE ([SucursalId], [NombreCaja]),
    CONSTRAINT [CK_Cajas_AnchoPapel] CHECK ([AnchoPapelMm] IN (58, 80)),
    CONSTRAINT [CK_Cajas_ImpresoraModo] CHECK ([ImpresoraModo] IN ('SPOOLER', 'ESCPOS_USB', 'ESCPOS_SERIAL', 'ESCPOS_TCP')),
    CONSTRAINT [CK_Cajas_TecladoVirtualModo] CHECK ([TecladoVirtualModo] IN ('COMPLETO', 'SOLO_NUMERICO', 'DESACTIVADO')),
    CONSTRAINT [CK_Cajas_ColumnasCuadricula] CHECK ([ColumnasCuadriculaPos] BETWEEN 3 AND 10)
);
GO

-- 1.5 Usuarios (Correo/Password para ADMIN y App Móvil + PIN táctil 4-8 dígitos)
CREATE TABLE [core].[Usuarios] (
    [UsuarioId]                INT              IDENTITY(1,1) NOT NULL,
    [SyncId]                   UNIQUEIDENTIFIER NOT NULL CONSTRAINT [DF_Usuarios_SyncId] DEFAULT (NEWSEQUENTIALID()),
    [NegocioId]                INT              NOT NULL,
    [SucursalId]               INT              NULL, -- NULL permitido solo para ADMIN global
    [RolCodigo]                VARCHAR(20)      NOT NULL,
    [NombreMostrar]            NVARCHAR(80)     NOT NULL,
    [Correo]                   NVARCHAR(150)    NULL,
    [PasswordHash]             NVARCHAR(255)    NULL,
    [PinHash]                  NVARCHAR(255)    NOT NULL,
    [PinLongitud]              TINYINT          NOT NULL,
    [EsAdministradorPrincipal] BIT              NOT NULL CONSTRAINT [DF_Usuarios_AdminPrinc] DEFAULT (0),
    [ColorTarjetaHex]          CHAR(7)          NOT NULL CONSTRAINT [DF_Usuarios_Color] DEFAULT ('#2563EB'),
    [Activo]                   BIT              NOT NULL CONSTRAINT [DF_Usuarios_Activo] DEFAULT (1),
    [UltimoAccesoUtc]          DATETIME2(0)     NULL,
    [FechaCreacionUtc]         DATETIME2(0)     NOT NULL CONSTRAINT [DF_Usuarios_Creado] DEFAULT (SYSUTCDATETIME()),
    [FechaActualizacionUtc]    DATETIME2(0)     NOT NULL CONSTRAINT [DF_Usuarios_Actualizado] DEFAULT (SYSUTCDATETIME()),
    CONSTRAINT [PK_Usuarios] PRIMARY KEY CLUSTERED ([UsuarioId]),
    CONSTRAINT [FK_Usuarios_Negocios] FOREIGN KEY ([NegocioId]) REFERENCES [core].[Negocios]([NegocioId]),
    CONSTRAINT [FK_Usuarios_Sucursales] FOREIGN KEY ([SucursalId]) REFERENCES [core].[Sucursales]([SucursalId]),
    CONSTRAINT [FK_Usuarios_Roles] FOREIGN KEY ([RolCodigo]) REFERENCES [core].[Roles]([RolCodigo]),
    CONSTRAINT [UQ_Usuarios_SyncId] UNIQUE ([SyncId]),
    CONSTRAINT [CK_Usuarios_PinLongitud] CHECK ([PinLongitud] BETWEEN 4 AND 8),
    CONSTRAINT [CK_Usuarios_ColorHex] CHECK ([ColorTarjetaHex] LIKE '#[0-9A-Fa-f][0-9A-Fa-f][0-9A-Fa-f][0-9A-Fa-f][0-9A-Fa-f][0-9A-Fa-f]'),
    CONSTRAINT [CK_Usuarios_CorreoFormato] CHECK ([Correo] IS NULL OR [Correo] LIKE '%_@_%._%'),
    CONSTRAINT [CK_Usuarios_CredencialesAdmin] CHECK ([RolCodigo] <> 'ADMIN' OR ([Correo] IS NOT NULL AND [PasswordHash] IS NOT NULL)),
    CONSTRAINT [CK_Usuarios_AdminPrincipalRol] CHECK ([EsAdministradorPrincipal] = 0 OR [RolCodigo] = 'ADMIN'),
    CONSTRAINT [CK_Usuarios_SucursalVendedor] CHECK ([RolCodigo] <> 'VENDEDOR' OR [SucursalId] IS NOT NULL)
);
GO

CREATE UNIQUE NONCLUSTERED INDEX [UX_Usuarios_Correo]
    ON [core].[Usuarios] ([Correo])
    WHERE [Correo] IS NOT NULL;
GO

CREATE UNIQUE NONCLUSTERED INDEX [UX_Usuarios_AdminPrincipalPorNegocio]
    ON [core].[Usuarios] ([NegocioId])
    WHERE [EsAdministradorPrincipal] = 1;
GO

-- 1.6 Licenciamiento futuro (PK Natural: ClaveLicencia)
CREATE TABLE [core].[Licencias] (
    [ClaveLicencia]       VARCHAR(64)  NOT NULL,
    [NegocioId]           INT          NOT NULL,
    [PlanTipo]            VARCHAR(20)  NOT NULL,
    [Estado]              VARCHAR(20)  NOT NULL,
    [MaxSucursales]       SMALLINT     NOT NULL CONSTRAINT [DF_Licencias_MaxSuc] DEFAULT (1),
    [MaxCajas]            SMALLINT     NOT NULL CONSTRAINT [DF_Licencias_MaxCaj] DEFAULT (1),
    [HuellaHardware]      VARCHAR(128) NULL,
    [FechaActivacionUtc]  DATETIME2(0) NULL,
    [FechaVencimientoUtc] DATETIME2(0) NULL,
    [UltimaValidacionUtc] DATETIME2(0) NULL,
    CONSTRAINT [PK_Licencias] PRIMARY KEY CLUSTERED ([ClaveLicencia]),
    CONSTRAINT [FK_Licencias_Negocios] FOREIGN KEY ([NegocioId]) REFERENCES [core].[Negocios]([NegocioId]),
    CONSTRAINT [CK_Licencias_Plan] CHECK ([PlanTipo] IN ('TRIAL', 'BASICO', 'PRO', 'MULTISUCURSAL')),
    CONSTRAINT [CK_Licencias_Estado] CHECK ([Estado] IN ('PENDIENTE', 'ACTIVA', 'VENCIDA', 'SUSPENDIDA', 'REVOCADA')),
    CONSTRAINT [CK_Licencias_Limites] CHECK ([MaxSucursales] >= 1 AND [MaxCajas] >= 1),
    CONSTRAINT [CK_Licencias_Fechas] CHECK ([FechaVencimientoUtc] IS NULL OR [FechaActivacionUtc] IS NULL OR [FechaVencimientoUtc] >= [FechaActivacionUtc])
);
GO

/* ============================================================================
   2. ESQUEMA [inv]: Departamentos, Catálogo de Productos, Stock y Kardex
   ============================================================================ */

-- 2.1 Departamentos
CREATE TABLE [inv].[Departamentos] (
    [DepartamentoId]  INT              IDENTITY(1,1) NOT NULL,
    [SyncId]          UNIQUEIDENTIFIER NOT NULL CONSTRAINT [DF_Departamentos_SyncId] DEFAULT (NEWSEQUENTIALID()),
    [NegocioId]       INT              NOT NULL,
    [Nombre]          NVARCHAR(80)     NOT NULL,
    [Descripcion]     NVARCHAR(200)    NULL,
    [ImagenRuta]      NVARCHAR(300)    NULL,
    [ColorTarjetaHex] CHAR(7)          NOT NULL CONSTRAINT [DF_Departamentos_Color] DEFAULT ('#EFF6FF'),
    [OrdenVisual]     INT              NOT NULL CONSTRAINT [DF_Departamentos_Orden] DEFAULT (0),
    [Activo]          BIT              NOT NULL CONSTRAINT [DF_Departamentos_Activo] DEFAULT (1),
    CONSTRAINT [PK_Departamentos] PRIMARY KEY CLUSTERED ([DepartamentoId]),
    CONSTRAINT [FK_Departamentos_Negocios] FOREIGN KEY ([NegocioId]) REFERENCES [core].[Negocios]([NegocioId]),
    CONSTRAINT [UQ_Departamentos_SyncId] UNIQUE ([SyncId]),
    CONSTRAINT [UQ_Departamentos_NegocioNombre] UNIQUE ([NegocioId], [Nombre]),
    CONSTRAINT [CK_Departamentos_Nombre] CHECK (LEN(LTRIM(RTRIM([Nombre]))) >= 2),
    CONSTRAINT [CK_Departamentos_ColorHex] CHECK ([ColorTarjetaHex] LIKE '#[0-9A-Fa-f][0-9A-Fa-f][0-9A-Fa-f][0-9A-Fa-f][0-9A-Fa-f][0-9A-Fa-f]')
);
GO

-- 2.2 Productos y Servicios (PK Natural: CodigoProducto / Código de Barras)
CREATE TABLE [inv].[Productos] (
    [CodigoProducto]        VARCHAR(50)      NOT NULL,
    [SyncId]                UNIQUEIDENTIFIER NOT NULL CONSTRAINT [DF_Productos_SyncId] DEFAULT (NEWSEQUENTIALID()),
    [NegocioId]             INT              NOT NULL,
    [DepartamentoId]        INT              NOT NULL,
    [Nombre]                NVARCHAR(150)    NOT NULL,
    [Descripcion]           NVARCHAR(300)    NULL,
    [TipoCodigoBarras]      VARCHAR(15)      NOT NULL CONSTRAINT [DF_Productos_TipoCod] DEFAULT ('EAN13'),
    [CodigoAutogenerado]    BIT              NOT NULL CONSTRAINT [DF_Productos_AutoCod] DEFAULT (0),
    [EsServicio]            BIT              NOT NULL CONSTRAINT [DF_Productos_EsServicio] DEFAULT (0),
    [ControlaStock]         BIT              NOT NULL CONSTRAINT [DF_Productos_ControlaStock] DEFAULT (1),
    [UnidadMedida]          VARCHAR(15)      NOT NULL CONSTRAINT [DF_Productos_Unidad] DEFAULT ('PZA'),
    [CostoCompra]           DECIMAL(12,2)    NOT NULL CONSTRAINT [DF_Productos_Costo] DEFAULT (0.00),
    [PrecioVenta]           DECIMAL(12,2)    NOT NULL,
    [ImagenRuta]            NVARCHAR(300)    NULL,
    [ColorTarjetaHex]       CHAR(7)          NOT NULL CONSTRAINT [DF_Productos_Color] DEFAULT ('#F8FAFC'),
    [PermiteVentaPorMonto]  BIT              NOT NULL CONSTRAINT [DF_Productos_VentaMonto] DEFAULT (0),
    [Activo]                BIT              NOT NULL CONSTRAINT [DF_Productos_Activo] DEFAULT (1),
    [FechaCreacionUtc]      DATETIME2(0)     NOT NULL CONSTRAINT [DF_Productos_Creado] DEFAULT (SYSUTCDATETIME()),
    [FechaActualizacionUtc] DATETIME2(0)     NOT NULL CONSTRAINT [DF_Productos_Actualizado] DEFAULT (SYSUTCDATETIME()),
    CONSTRAINT [PK_Productos] PRIMARY KEY CLUSTERED ([CodigoProducto]),
    CONSTRAINT [FK_Productos_Negocios] FOREIGN KEY ([NegocioId]) REFERENCES [core].[Negocios]([NegocioId]),
    CONSTRAINT [FK_Productos_Departamentos] FOREIGN KEY ([DepartamentoId]) REFERENCES [inv].[Departamentos]([DepartamentoId]),
    CONSTRAINT [UQ_Productos_SyncId] UNIQUE ([SyncId]),
    CONSTRAINT [CK_Productos_CodigoNoVacio] CHECK (LEN(LTRIM(RTRIM([CodigoProducto]))) >= 1 AND [CodigoProducto] NOT LIKE '% %'),
    CONSTRAINT [CK_Productos_TipoCodigo] CHECK ([TipoCodigoBarras] IN ('EAN13', 'CODE128', 'UPC', 'INTERNO')),
    CONSTRAINT [CK_Productos_Unidad] CHECK ([UnidadMedida] IN ('PZA', 'KG', 'LT', 'MT', 'CAJA', 'SRV')),
    CONSTRAINT [CK_Productos_Montos] CHECK ([CostoCompra] >= 0.00 AND [PrecioVenta] >= 0.00),
    CONSTRAINT [CK_Productos_ServicioSinStock] CHECK ([EsServicio] = 0 OR [ControlaStock] = 0),
    CONSTRAINT [CK_Productos_ColorHex] CHECK ([ColorTarjetaHex] LIKE '#[0-9A-Fa-f][0-9A-Fa-f][0-9A-Fa-f][0-9A-Fa-f][0-9A-Fa-f][0-9A-Fa-f]')
);
GO

CREATE NONCLUSTERED INDEX [IX_Productos_Departamento]
    ON [inv].[Productos] ([DepartamentoId])
    INCLUDE ([Nombre], [PrecioVenta], [Activo]);
GO

-- 2.3 Inventario por Sucursal (PK Natural Compuesta: SucursalId + CodigoProducto)
CREATE TABLE [inv].[InventarioSucursal] (
    [SucursalId]            INT           NOT NULL,
    [CodigoProducto]        VARCHAR(50)   NOT NULL,
    [StockActual]           DECIMAL(12,3) NOT NULL CONSTRAINT [DF_InvSuc_StockActual] DEFAULT (0.000),
    [StockReservado]        DECIMAL(12,3) NOT NULL CONSTRAINT [DF_InvSuc_StockReservado] DEFAULT (0.000),
    [StockDisponible]       AS ([StockActual] - [StockReservado]) PERSISTED,
    [StockMinimo]           DECIMAL(12,3) NOT NULL CONSTRAINT [DF_InvSuc_StockMinimo] DEFAULT (0.000),
    [PrecioVentaSucursal]   DECIMAL(12,2) NULL,
    [FechaActualizacionUtc] DATETIME2(0)  NOT NULL CONSTRAINT [DF_InvSuc_Actualizado] DEFAULT (SYSUTCDATETIME()),
    CONSTRAINT [PK_InventarioSucursal] PRIMARY KEY CLUSTERED ([SucursalId], [CodigoProducto]),
    CONSTRAINT [FK_InvSuc_Sucursales] FOREIGN KEY ([SucursalId]) REFERENCES [core].[Sucursales]([SucursalId]),
    CONSTRAINT [FK_InvSuc_Productos] FOREIGN KEY ([CodigoProducto]) REFERENCES [inv].[Productos]([CodigoProducto]),
    CONSTRAINT [CK_InvSuc_StocksNoNegativos] CHECK ([StockActual] >= 0 AND [StockReservado] >= 0 AND [StockMinimo] >= 0),
    CONSTRAINT [CK_InvSuc_ReservadoNoExcedeActual] CHECK ([StockReservado] <= [StockActual]),
    CONSTRAINT [CK_InvSuc_PrecioSucursal] CHECK ([PrecioVentaSucursal] IS NULL OR [PrecioVentaSucursal] >= 0.00)
);
GO

-- 2.4 Kardex de Inventario (Auditoría inmutable de movimientos y reservas)
CREATE TABLE [inv].[KardexInventario] (
    [KardexId]                BIGINT        IDENTITY(1,1) NOT NULL,
    [SucursalId]              INT           NOT NULL,
    [CodigoProducto]          VARCHAR(50)   NOT NULL,
    [UsuarioId]               INT           NOT NULL,
    [TipoMovimiento]          VARCHAR(25)   NOT NULL,
    [Cantidad]                DECIMAL(12,3) NOT NULL,
    [StockActualPrevio]       DECIMAL(12,3) NOT NULL,
    [StockActualPosterior]    DECIMAL(12,3) NOT NULL,
    [StockReservadoPrevio]    DECIMAL(12,3) NOT NULL,
    [StockReservadoPosterior] DECIMAL(12,3) NOT NULL,
    [ReferenciaTipo]          VARCHAR(25)   NOT NULL,
    [ReferenciaId]            BIGINT        NULL,
    [Motivo]                  NVARCHAR(200) NULL,
    [FechaHoraUtc]            DATETIME2(3)  NOT NULL CONSTRAINT [DF_Kardex_Fecha] DEFAULT (SYSUTCDATETIME()),
    CONSTRAINT [PK_KardexInventario] PRIMARY KEY CLUSTERED ([KardexId]),
    CONSTRAINT [FK_Kardex_Sucursales] FOREIGN KEY ([SucursalId]) REFERENCES [core].[Sucursales]([SucursalId]),
    CONSTRAINT [FK_Kardex_Productos] FOREIGN KEY ([CodigoProducto]) REFERENCES [inv].[Productos]([CodigoProducto]),
    CONSTRAINT [FK_Kardex_Usuarios] FOREIGN KEY ([UsuarioId]) REFERENCES [core].[Usuarios]([UsuarioId]),
    CONSTRAINT [CK_Kardex_Tipo] CHECK ([TipoMovimiento] IN (
        'VENTA', 'COMPRA', 'RESERVA_PEDIDO', 'ENTREGA_PEDIDO', 'LIBERACION_RESERVA',
        'DEVOLUCION_CLIENTE', 'DEVOLUCION_PROVEEDOR', 'AJUSTE_POSITIVO', 'AJUSTE_NEGATIVO', 'STOCK_INICIAL'
    )),
    CONSTRAINT [CK_Kardex_RefTipo] CHECK ([ReferenciaTipo] IN ('VENTA', 'PEDIDO', 'COMPRA', 'DEVOLUCION', 'AJUSTE_MANUAL')),
    CONSTRAINT [CK_Kardex_CantidadPositiva] CHECK ([Cantidad] > 0),
    CONSTRAINT [CK_Kardex_SaldosNoNegativos] CHECK (
        [StockActualPrevio] >= 0 AND [StockActualPosterior] >= 0 AND
        [StockReservadoPrevio] >= 0 AND [StockReservadoPosterior] >= 0 AND
        [StockReservadoPosterior] <= [StockActualPosterior]
    )
);
GO

CREATE NONCLUSTERED INDEX [IX_Kardex_SucursalProductoFecha]
    ON [inv].[KardexInventario] ([SucursalId], [CodigoProducto], [FechaHoraUtc] DESC);
GO

/* ============================================================================
   3. ESQUEMA [promo]: Motor de Promociones, Vigencias y Reactivaciones
   ============================================================================ */

-- 3.1 Definición de Promociones
CREATE TABLE [promo].[Promociones] (
    [PromocionId]                INT              IDENTITY(1,1) NOT NULL,
    [SyncId]                     UNIQUEIDENTIFIER NOT NULL CONSTRAINT [DF_Promos_SyncId] DEFAULT (NEWSEQUENTIALID()),
    [NegocioId]                  INT              NOT NULL,
    [Nombre]                     NVARCHAR(120)    NOT NULL,
    [Descripcion]                NVARCHAR(300)    NULL,
    [TipoPromocion]              VARCHAR(20)      NOT NULL,
    [Alcance]                    VARCHAR(25)      NOT NULL,
    [ValorDescuento]             DECIMAL(12,2)    NULL,
    [CantidadCompraNxM]          INT              NULL,
    [CantidadPagaNxM]            INT              NULL,
    [MontoMinimoCompra]          DECIMAL(12,2)    NULL,
    [CantidadMinimaCompra]       DECIMAL(12,3)    NULL,
    [FechaInicio]                DATETIME2(0)     NOT NULL,
    [FechaFin]                   DATETIME2(0)     NULL,
    [Activa]                     BIT              NOT NULL CONSTRAINT [DF_Promos_Activa] DEFAULT (1),
    [VecesReactivada]            INT              NOT NULL CONSTRAINT [DF_Promos_Reactivada] DEFAULT (0),
    [FechaUltimaReactivacionUtc] DATETIME2(0)     NULL,
    [CreadoPorUsuarioId]         INT              NOT NULL,
    [FechaCreacionUtc]           DATETIME2(0)     NOT NULL CONSTRAINT [DF_Promos_Creado] DEFAULT (SYSUTCDATETIME()),
    [FechaActualizacionUtc]      DATETIME2(0)     NOT NULL CONSTRAINT [DF_Promos_Actualizado] DEFAULT (SYSUTCDATETIME()),
    CONSTRAINT [PK_Promociones] PRIMARY KEY CLUSTERED ([PromocionId]),
    CONSTRAINT [FK_Promos_Negocios] FOREIGN KEY ([NegocioId]) REFERENCES [core].[Negocios]([NegocioId]),
    CONSTRAINT [FK_Promos_Usuarios] FOREIGN KEY ([CreadoPorUsuarioId]) REFERENCES [core].[Usuarios]([UsuarioId]),
    CONSTRAINT [UQ_Promos_SyncId] UNIQUE ([SyncId]),
    CONSTRAINT [CK_Promos_Tipo] CHECK ([TipoPromocion] IN ('PORCENTAJE', 'MONTO_FIJO', 'NXM', 'REGALO_COMPRA')),
    CONSTRAINT [CK_Promos_Alcance] CHECK ([Alcance] IN ('PRODUCTOS_ESPECIFICOS', 'COMPRA_GENERAL')),
    CONSTRAINT [CK_Promos_Vigencia] CHECK ([FechaFin] IS NULL OR [FechaFin] >= [FechaInicio]),
    CONSTRAINT [CK_Promos_Reactivaciones] CHECK ([VecesReactivada] >= 0),
    CONSTRAINT [CK_Promos_Minimos] CHECK (
        ([MontoMinimoCompra] IS NULL OR [MontoMinimoCompra] > 0) AND
        ([CantidadMinimaCompra] IS NULL OR [CantidadMinimaCompra] > 0)
    ),
    CONSTRAINT [CK_Promos_ReglasPorTipo] CHECK (
        ([TipoPromocion] = 'PORCENTAJE' AND [ValorDescuento] > 0 AND [ValorDescuento] <= 100 AND [CantidadCompraNxM] IS NULL AND [CantidadPagaNxM] IS NULL) OR
        ([TipoPromocion] = 'MONTO_FIJO' AND [ValorDescuento] > 0 AND [CantidadCompraNxM] IS NULL AND [CantidadPagaNxM] IS NULL) OR
        ([TipoPromocion] = 'NXM' AND [CantidadCompraNxM] >= 2 AND [CantidadPagaNxM] >= 1 AND [CantidadPagaNxM] < [CantidadCompraNxM] AND [ValorDescuento] IS NULL) OR
        ([TipoPromocion] = 'REGALO_COMPRA' AND [ValorDescuento] IS NULL AND [CantidadCompraNxM] IS NULL AND [CantidadPagaNxM] IS NULL)
    )
);
GO

-- 3.2 Productos Condición (PK Natural Compuesta)
CREATE TABLE [promo].[PromocionProductosCondicion] (
    [PromocionId]       INT           NOT NULL,
    [CodigoProducto]    VARCHAR(50)   NOT NULL,
    [CantidadRequerida] DECIMAL(12,3) NOT NULL CONSTRAINT [DF_PromoCond_Cant] DEFAULT (1.000),
    CONSTRAINT [PK_PromocionProductosCondicion] PRIMARY KEY CLUSTERED ([PromocionId], [CodigoProducto]),
    CONSTRAINT [FK_PromoCond_Promociones] FOREIGN KEY ([PromocionId]) REFERENCES [promo].[Promociones]([PromocionId]),
    CONSTRAINT [FK_PromoCond_Productos] FOREIGN KEY ([CodigoProducto]) REFERENCES [inv].[Productos]([CodigoProducto]),
    CONSTRAINT [CK_PromoCond_Cantidad] CHECK ([CantidadRequerida] > 0)
);
GO

-- 3.3 Productos Beneficio / Regalo (PK Natural Compuesta)
CREATE TABLE [promo].[PromocionProductosBeneficio] (
    [PromocionId]       INT           NOT NULL,
    [CodigoProducto]    VARCHAR(50)   NOT NULL,
    [CantidadBeneficio] DECIMAL(12,3) NOT NULL CONSTRAINT [DF_PromoBen_Cant] DEFAULT (1.000),
    [EsRegalo]          BIT           NOT NULL CONSTRAINT [DF_PromoBen_Regalo] DEFAULT (0),
    CONSTRAINT [PK_PromocionProductosBeneficio] PRIMARY KEY CLUSTERED ([PromocionId], [CodigoProducto]),
    CONSTRAINT [FK_PromoBen_Promociones] FOREIGN KEY ([PromocionId]) REFERENCES [promo].[Promociones]([PromocionId]),
    CONSTRAINT [FK_PromoBen_Productos] FOREIGN KEY ([CodigoProducto]) REFERENCES [inv].[Productos]([CodigoProducto]),
    CONSTRAINT [CK_PromoBen_Cantidad] CHECK ([CantidadBeneficio] > 0)
);
GO

-- 3.4 Bitácora de Reactivaciones y Cambios de Vigencia
CREATE TABLE [promo].[HistorialReactivaciones] (
    [HistorialReactivacionId] BIGINT        IDENTITY(1,1) NOT NULL,
    [PromocionId]             INT           NOT NULL,
    [UsuarioId]               INT           NOT NULL,
    [FechaInicioAnterior]     DATETIME2(0)  NOT NULL,
    [FechaFinAnterior]        DATETIME2(0)  NULL,
    [FechaInicioNueva]        DATETIME2(0)  NOT NULL,
    [FechaFinNueva]           DATETIME2(0)  NULL,
    [Motivo]                  NVARCHAR(200) NULL,
    [FechaRegistroUtc]        DATETIME2(0)  NOT NULL CONSTRAINT [DF_PromoReact_Fecha] DEFAULT (SYSUTCDATETIME()),
    CONSTRAINT [PK_HistorialReactivaciones] PRIMARY KEY CLUSTERED ([HistorialReactivacionId]),
    CONSTRAINT [FK_PromoReact_Promociones] FOREIGN KEY ([PromocionId]) REFERENCES [promo].[Promociones]([PromocionId]),
    CONSTRAINT [FK_PromoReact_Usuarios] FOREIGN KEY ([UsuarioId]) REFERENCES [core].[Usuarios]([UsuarioId]),
    CONSTRAINT [CK_PromoReact_FechasNuevas] CHECK ([FechaFinNueva] IS NULL OR [FechaFinNueva] >= [FechaInicioNueva])
);
GO

/* ============================================================================
   4. ESQUEMA [prov]: Proveedores y Órdenes de Compra
   ============================================================================ */

-- 4.1 Agenda de Proveedores
CREATE TABLE [prov].[Proveedores] (
    [ProveedorId]      INT              IDENTITY(1,1) NOT NULL,
    [SyncId]           UNIQUEIDENTIFIER NOT NULL CONSTRAINT [DF_Proveedores_SyncId] DEFAULT (NEWSEQUENTIALID()),
    [NegocioId]        INT              NOT NULL,
    [NombreComercial]  NVARCHAR(120)    NOT NULL,
    [NombreContacto]   NVARCHAR(100)    NULL,
    [Telefono]         VARCHAR(20)      NOT NULL,
    [Correo]           NVARCHAR(150)    NULL,
    [Rfc]              VARCHAR(13)      NULL,
    [Notas]            NVARCHAR(300)    NULL,
    [Activo]           BIT              NOT NULL CONSTRAINT [DF_Proveedores_Activo] DEFAULT (1),
    [FechaCreacionUtc] DATETIME2(0)     NOT NULL CONSTRAINT [DF_Proveedores_Creado] DEFAULT (SYSUTCDATETIME()),
    CONSTRAINT [PK_Proveedores] PRIMARY KEY CLUSTERED ([ProveedorId]),
    CONSTRAINT [FK_Proveedores_Negocios] FOREIGN KEY ([NegocioId]) REFERENCES [core].[Negocios]([NegocioId]),
    CONSTRAINT [UQ_Proveedores_SyncId] UNIQUE ([SyncId]),
    CONSTRAINT [CK_Proveedores_Nombre] CHECK (LEN(LTRIM(RTRIM([NombreComercial]))) >= 2),
    CONSTRAINT [CK_Proveedores_Telefono] CHECK (LEN(LTRIM(RTRIM([Telefono]))) >= 7),
    CONSTRAINT [CK_Proveedores_Correo] CHECK ([Correo] IS NULL OR [Correo] LIKE '%_@_%._%')
);
GO

-- 4.2 Órdenes de Compra (Pedidos a Proveedores)
CREATE TABLE [prov].[OrdenesCompra] (
    [OrdenCompraId]        BIGINT           IDENTITY(1,1) NOT NULL,
    [SyncId]               UNIQUEIDENTIFIER NOT NULL CONSTRAINT [DF_OrdComp_SyncId] DEFAULT (NEWSEQUENTIALID()),
    [SucursalId]           INT              NOT NULL,
    [ProveedorId]          INT              NOT NULL,
    [UsuarioId]            INT              NOT NULL,
    [FolioOrden]           VARCHAR(30)      NOT NULL,
    [FechaEmisionUtc]      DATETIME2(0)     NOT NULL CONSTRAINT [DF_OrdComp_Fecha] DEFAULT (SYSUTCDATETIME()),
    [FechaEstimadaEntrega] DATE             NULL,
    [Estado]               VARCHAR(20)      NOT NULL CONSTRAINT [DF_OrdComp_Estado] DEFAULT ('PENDIENTE'),
    [Observaciones]        NVARCHAR(300)    NULL,
    CONSTRAINT [PK_OrdenesCompra] PRIMARY KEY CLUSTERED ([OrdenCompraId]),
    CONSTRAINT [FK_OrdComp_Sucursales] FOREIGN KEY ([SucursalId]) REFERENCES [core].[Sucursales]([SucursalId]),
    CONSTRAINT [FK_OrdComp_Proveedores] FOREIGN KEY ([ProveedorId]) REFERENCES [prov].[Proveedores]([ProveedorId]),
    CONSTRAINT [FK_OrdComp_Usuarios] FOREIGN KEY ([UsuarioId]) REFERENCES [core].[Usuarios]([UsuarioId]),
    CONSTRAINT [UQ_OrdComp_SyncId] UNIQUE ([SyncId]),
    CONSTRAINT [UQ_OrdComp_SucursalFolio] UNIQUE ([SucursalId], [FolioOrden]),
    CONSTRAINT [CK_OrdComp_Estado] CHECK ([Estado] IN ('PENDIENTE', 'ENVIADA', 'PARCIAL', 'RECIBIDA', 'CANCELADA'))
);
GO

-- 4.3 Detalle de Órdenes de Compra (PK Natural Compuesta)
CREATE TABLE [prov].[DetalleOrdenesCompra] (
    [OrdenCompraId]         BIGINT        NOT NULL,
    [CodigoProducto]        VARCHAR(50)   NOT NULL,
    [CantidadSolicitada]    DECIMAL(12,3) NOT NULL,
    [CostoUnitarioEstimado] DECIMAL(12,2) NOT NULL,
    [SubtotalEstimado]      AS (CAST([CantidadSolicitada] * [CostoUnitarioEstimado] AS DECIMAL(14,2))) PERSISTED,
    CONSTRAINT [PK_DetalleOrdenesCompra] PRIMARY KEY CLUSTERED ([OrdenCompraId], [CodigoProducto]),
    CONSTRAINT [FK_DetOrdComp_Orden] FOREIGN KEY ([OrdenCompraId]) REFERENCES [prov].[OrdenesCompra]([OrdenCompraId]),
    CONSTRAINT [FK_DetOrdComp_Prod] FOREIGN KEY ([CodigoProducto]) REFERENCES [inv].[Productos]([CodigoProducto]),
    CONSTRAINT [CK_DetOrdComp_Valores] CHECK ([CantidadSolicitada] > 0 AND [CostoUnitarioEstimado] >= 0)
);
GO

/* ============================================================================
   5. ESQUEMA [pos]: Caja, Categorías, Gastos Recurrentes, Ventas, Pedidos, Dev.
   ============================================================================ */

-- 5.1 Catálogo de Métodos de Pago (PK Natural)
CREATE TABLE [pos].[MetodosPago] (
    [MetodoPagoCodigo] VARCHAR(20)  NOT NULL,
    [Nombre]           NVARCHAR(50) NOT NULL,
    [RequiereTerminal] BIT          NOT NULL CONSTRAINT [DF_MetPago_Term] DEFAULT (0),
    [Activo]           BIT          NOT NULL CONSTRAINT [DF_MetPago_Act] DEFAULT (1),
    CONSTRAINT [PK_MetodosPago] PRIMARY KEY CLUSTERED ([MetodoPagoCodigo]),
    CONSTRAINT [CK_MetodosPago_Codigo] CHECK ([MetodoPagoCodigo] IN ('EFECTIVO', 'TARJETA_MP', 'TRANSFERENCIA'))
);
GO

-- 5.2 Naturalezas Contables Fijas de Movimientos de Caja (PK Natural)
CREATE TABLE [pos].[NaturalezasMovimientoCaja] (
    [NaturalezaCodigo]         VARCHAR(30)  NOT NULL,
    [Nombre]                   NVARCHAR(80) NOT NULL,
    [Signo]                    SMALLINT     NOT NULL, -- +1 Entrada, -1 Salida
    [EsAutomatico]             BIT          NOT NULL, -- 1 = Generado por el POS, 0 = Manual
    [PermiteCategoriasUsuario] BIT          NOT NULL, -- 1 = El admin puede crear categorías aquí
    [AfectaUtilidadOperativa]  BIT          NOT NULL, -- Distingue gasto real vs. retiro/traslado
    CONSTRAINT [PK_NaturalezasMovimientoCaja] PRIMARY KEY CLUSTERED ([NaturalezaCodigo]),
    CONSTRAINT [CK_NatMovCaja_Signo] CHECK ([Signo] IN (-1, 1)),
    CONSTRAINT [CK_NatMovCaja_CatSoloManual] CHECK ([EsAutomatico] = 0 OR [PermiteCategoriasUsuario] = 0)
);
GO

-- 5.3 Categorías Personalizables de Gastos, Retiros e Ingresos Extraordinarios
CREATE TABLE [pos].[CategoriasMovimientoCaja] (
    [CategoriaMovimientoId]     INT              IDENTITY(1,1) NOT NULL,
    [SyncId]                    UNIQUEIDENTIFIER NOT NULL CONSTRAINT [DF_CatMovCaja_SyncId] DEFAULT (NEWSEQUENTIALID()),
    [NegocioId]                 INT              NOT NULL,
    [NaturalezaCodigo]          VARCHAR(30)      NOT NULL,
    [Nombre]                    NVARCHAR(80)     NOT NULL,
    [Descripcion]               NVARCHAR(200)    NULL,
    [RequiereAutorizacionAdmin] BIT              NOT NULL CONSTRAINT [DF_CatMovCaja_Auth] DEFAULT (0),
    [RequiereConcepto]          BIT              NOT NULL CONSTRAINT [DF_CatMovCaja_ReqConcepto] DEFAULT (0),
    [Activo]                    BIT              NOT NULL CONSTRAINT [DF_CatMovCaja_Activo] DEFAULT (1),
    [FechaCreacionUtc]          DATETIME2(0)     NOT NULL CONSTRAINT [DF_CatMovCaja_Creado] DEFAULT (SYSUTCDATETIME()),
    CONSTRAINT [PK_CategoriasMovimientoCaja] PRIMARY KEY CLUSTERED ([CategoriaMovimientoId]),
    CONSTRAINT [FK_CatMovCaja_Negocio] FOREIGN KEY ([NegocioId]) REFERENCES [core].[Negocios]([NegocioId]),
    CONSTRAINT [FK_CatMovCaja_Naturaleza] FOREIGN KEY ([NaturalezaCodigo]) REFERENCES [pos].[NaturalezasMovimientoCaja]([NaturalezaCodigo]),
    CONSTRAINT [UQ_CatMovCaja_SyncId] UNIQUE ([SyncId]),
    CONSTRAINT [UQ_CatMovCaja_NegocioNatNombre] UNIQUE ([NegocioId], [NaturalezaCodigo], [Nombre]),
    CONSTRAINT [UQ_CatMovCaja_IdNaturaleza] UNIQUE ([CategoriaMovimientoId], [NaturalezaCodigo]),
    CONSTRAINT [CK_CatMovCaja_Nombre] CHECK (LEN(LTRIM(RTRIM([Nombre]))) >= 2),
    CONSTRAINT [CK_CatMovCaja_NaturalezaPermitida] CHECK ([NaturalezaCodigo] IN ('GASTO_OPERATIVO', 'RETIRO_CAJA', 'INGRESO_EXTRA'))
);
GO

-- 5.4 Plantillas y Programación de Gastos Operativos Recurrentes
CREATE TABLE [pos].[GastosRecurrentes] (
    [GastoRecurrenteId]      INT              IDENTITY(1,1) NOT NULL,
    [SyncId]                 UNIQUEIDENTIFIER NOT NULL CONSTRAINT [DF_GasRec_SyncId] DEFAULT (NEWSEQUENTIALID()),
    [SucursalId]             INT              NOT NULL,
    [NaturalezaCodigo]       VARCHAR(30)      NOT NULL CONSTRAINT [DF_GasRec_Nat] DEFAULT ('GASTO_OPERATIVO'),
    [CategoriaMovimientoId]  INT              NOT NULL,
    [ConceptoBase]           NVARCHAR(200)    NOT NULL,
    [MontoEstimado]          DECIMAL(12,2)    NOT NULL,
    [EsMontoVariable]        BIT              NOT NULL CONSTRAINT [DF_GasRec_Var] DEFAULT (0),
    [Frecuencia]             VARCHAR(15)      NOT NULL,
    [DiaVencimiento]         TINYINT          NULL,
    [FechaInicio]            DATE             NOT NULL,
    [ProximaFechaPago]       DATE             NOT NULL,
    [FechaFin]               DATE             NULL,
    [DiasAnticipacionAlerta] TINYINT          NOT NULL CONSTRAINT [DF_GasRec_Alerta] DEFAULT (3),
    [Activo]                 BIT              NOT NULL CONSTRAINT [DF_GasRec_Activo] DEFAULT (1),
    [CreadoPorUsuarioId]     INT              NOT NULL,
    [FechaCreacionUtc]       DATETIME2(0)     NOT NULL CONSTRAINT [DF_GasRec_Creado] DEFAULT (SYSUTCDATETIME()),
    CONSTRAINT [PK_GastosRecurrentes] PRIMARY KEY CLUSTERED ([GastoRecurrenteId]),
    CONSTRAINT [FK_GasRec_Sucursales] FOREIGN KEY ([SucursalId]) REFERENCES [core].[Sucursales]([SucursalId]),
    CONSTRAINT [FK_GasRec_Usuario] FOREIGN KEY ([CreadoPorUsuarioId]) REFERENCES [core].[Usuarios]([UsuarioId]),
    CONSTRAINT [FK_GasRec_Categoria] FOREIGN KEY ([CategoriaMovimientoId], [NaturalezaCodigo])
        REFERENCES [pos].[CategoriasMovimientoCaja]([CategoriaMovimientoId], [NaturalezaCodigo]),
    CONSTRAINT [UQ_GasRec_SyncId] UNIQUE ([SyncId]),
    CONSTRAINT [CK_GasRec_SoloGastoOperativo] CHECK ([NaturalezaCodigo] = 'GASTO_OPERATIVO'),
    CONSTRAINT [CK_GasRec_Concepto] CHECK (LEN(LTRIM(RTRIM([ConceptoBase]))) >= 3),
    CONSTRAINT [CK_GasRec_MontoPositivo] CHECK ([MontoEstimado] > 0.00),
    CONSTRAINT [CK_GasRec_Frecuencia] CHECK ([Frecuencia] IN ('DIARIO', 'SEMANAL', 'QUINCENAL', 'MENSUAL', 'BIMESTRAL', 'ANUAL')),
    CONSTRAINT [CK_GasRec_DiaVencimiento] CHECK (
        ([Frecuencia] IN ('DIARIO', 'QUINCENAL') AND [DiaVencimiento] IS NULL) OR
        ([Frecuencia] = 'SEMANAL' AND ([DiaVencimiento] IS NULL OR [DiaVencimiento] BETWEEN 1 AND 7)) OR
        ([Frecuencia] IN ('MENSUAL', 'BIMESTRAL', 'ANUAL') AND ([DiaVencimiento] IS NULL OR [DiaVencimiento] BETWEEN 1 AND 31))
    ),
    CONSTRAINT [CK_GasRec_Fechas] CHECK (
        [ProximaFechaPago] >= [FechaInicio] AND
        ([FechaFin] IS NULL OR [FechaFin] >= [FechaInicio])
    ),
    CONSTRAINT [CK_GasRec_DiasAlerta] CHECK ([DiasAnticipacionAlerta] BETWEEN 0 AND 30)
);
GO

CREATE NONCLUSTERED INDEX [IX_GastosRecurrentes_SucursalProximo]
    ON [pos].[GastosRecurrentes] ([SucursalId], [ProximaFechaPago])
    WHERE [Activo] = 1;
GO

-- 5.4b Cuadrícula de Accesos Rápidos del POS Touch
CREATE TABLE [pos].[AccesosRapidosPos] (
    [AccesoRapidoId]  INT          IDENTITY(1,1) NOT NULL,
    [SucursalId]      INT          NOT NULL,
    [TipoAcceso]      VARCHAR(20)  NOT NULL,
    [CodigoProducto]  VARCHAR(50)  NULL,
    [DepartamentoId]  INT          NULL,
    [EtiquetaCorta]   NVARCHAR(40) NOT NULL,
    [ColorTarjetaHex] CHAR(7)      NOT NULL CONSTRAINT [DF_AccRap_Color] DEFAULT ('#EFF6FF'),
    [PosicionOrden]   INT          NOT NULL CONSTRAINT [DF_AccRap_Orden] DEFAULT (0),
    [Activo]          BIT          NOT NULL CONSTRAINT [DF_AccRap_Activo] DEFAULT (1),
    CONSTRAINT [PK_AccesosRapidosPos] PRIMARY KEY CLUSTERED ([AccesoRapidoId]),
    CONSTRAINT [FK_AccRap_Sucursal] FOREIGN KEY ([SucursalId]) REFERENCES [core].[Sucursales]([SucursalId]),
    CONSTRAINT [FK_AccRap_Producto] FOREIGN KEY ([CodigoProducto]) REFERENCES [inv].[Productos]([CodigoProducto]),
    CONSTRAINT [FK_AccRap_Departamento] FOREIGN KEY ([DepartamentoId]) REFERENCES [inv].[Departamentos]([DepartamentoId]),
    CONSTRAINT [CK_AccRap_Tipo] CHECK ([TipoAcceso] IN ('PRODUCTO', 'DEPARTAMENTO', 'VENTA_RAPIDA')),
    CONSTRAINT [CK_AccRap_Etiqueta] CHECK (LEN(LTRIM(RTRIM([EtiquetaCorta]))) >= 1),
    CONSTRAINT [CK_AccRap_ColorHex] CHECK ([ColorTarjetaHex] LIKE '#[0-9A-Fa-f][0-9A-Fa-f][0-9A-Fa-f][0-9A-Fa-f][0-9A-Fa-f][0-9A-Fa-f]'),
    CONSTRAINT [CK_AccRap_Exclusividad] CHECK (
        ([TipoAcceso] = 'PRODUCTO'     AND [CodigoProducto] IS NOT NULL AND [DepartamentoId] IS NULL) OR
        ([TipoAcceso] = 'DEPARTAMENTO' AND [DepartamentoId] IS NOT NULL AND [CodigoProducto] IS NULL) OR
        ([TipoAcceso] = 'VENTA_RAPIDA' AND [CodigoProducto] IS NULL     AND [DepartamentoId] IS NULL)
    )
);
GO

CREATE NONCLUSTERED INDEX [IX_AccesosRapidosPos_SucursalOrden]
    ON [pos].[AccesosRapidosPos] ([SucursalId], [PosicionOrden])
    WHERE [Activo] = 1;
GO

-- 5.5 Cortes de Caja (Solo cierre/corte, sin sesiones obligatorias)
CREATE TABLE [pos].[CortesCaja] (
    [CorteCajaId]           BIGINT           IDENTITY(1,1) NOT NULL,
    [SyncId]                UNIQUEIDENTIFIER NOT NULL CONSTRAINT [DF_CorteCaja_SyncId] DEFAULT (NEWSEQUENTIALID()),
    [CajaId]                INT              NOT NULL,
    [UsuarioCierreId]       INT              NOT NULL,
    [FechaInicioPeriodoUtc] DATETIME2(0)     NOT NULL,
    [FechaCierreUtc]        DATETIME2(0)     NOT NULL CONSTRAINT [DF_CorteCaja_FecCie] DEFAULT (SYSUTCDATETIME()),
    [TotalVentasEfectivo]   DECIMAL(12,2)    NOT NULL CONSTRAINT [DF_CorteCaja_VenEf] DEFAULT (0.00),
    [TotalVentasTarjetaMp]  DECIMAL(12,2)    NOT NULL CONSTRAINT [DF_CorteCaja_VenMp] DEFAULT (0.00),
    [TotalVentasTransf]     DECIMAL(12,2)    NOT NULL CONSTRAINT [DF_CorteCaja_VenTr] DEFAULT (0.00),
    [TotalIngresosExtra]    DECIMAL(12,2)    NOT NULL CONSTRAINT [DF_CorteCaja_IngEx] DEFAULT (0.00),
    [TotalGastosOperativos] DECIMAL(12,2)    NOT NULL CONSTRAINT [DF_CorteCaja_GasOp] DEFAULT (0.00),
    [TotalRetirosCaja]      DECIMAL(12,2)    NOT NULL CONSTRAINT [DF_CorteCaja_RetCa] DEFAULT (0.00),
    [TotalDevolucionesEf]   DECIMAL(12,2)    NOT NULL CONSTRAINT [DF_CorteCaja_DevEf] DEFAULT (0.00),
    [EfectivoEsperado]      DECIMAL(12,2)    NOT NULL,
    [EfectivoContado]       DECIMAL(12,2)    NOT NULL,
    [DiferenciaCierre]      AS ([EfectivoContado] - [EfectivoEsperado]) PERSISTED,
    [ObservacionesCierre]   NVARCHAR(300)    NULL,
    CONSTRAINT [PK_CortesCaja] PRIMARY KEY CLUSTERED ([CorteCajaId]),
    CONSTRAINT [FK_CorteCaja_Cajas] FOREIGN KEY ([CajaId]) REFERENCES [core].[Cajas]([CajaId]),
    CONSTRAINT [FK_CorteCaja_Usuario] FOREIGN KEY ([UsuarioCierreId]) REFERENCES [core].[Usuarios]([UsuarioId]),
    CONSTRAINT [UQ_CorteCaja_SyncId] UNIQUE ([SyncId]),
    CONSTRAINT [CK_CorteCaja_Fechas] CHECK ([FechaCierreUtc] >= [FechaInicioPeriodoUtc]),
    CONSTRAINT [CK_CorteCaja_MontosNoNegativos] CHECK (
        [TotalVentasEfectivo] >= 0.00 AND
        [TotalVentasTarjetaMp] >= 0.00 AND
        [TotalVentasTransf] >= 0.00 AND
        [TotalIngresosExtra] >= 0.00 AND
        [TotalGastosOperativos] >= 0.00 AND
        [TotalRetirosCaja] >= 0.00 AND
        [TotalDevolucionesEf] >= 0.00 AND
        [EfectivoEsperado] >= 0.00 AND
        [EfectivoContado] >= 0.00
    )
);
GO

CREATE NONCLUSTERED INDEX [IX_CortesCaja_CajaFecha]
    ON [pos].[CortesCaja] ([CajaId], [FechaCierreUtc] DESC);
GO

-- 5.6 Bitácora Auditable de Aperturas Físicas del Cajón (Pulso ESC/POS 0x1B 0x70)
CREATE TABLE [pos].[AperturasCajon] (
    [AperturaCajonId] BIGINT        IDENTITY(1,1) NOT NULL,
    [CajaId]          INT           NOT NULL,
    [CorteCajaId]     BIGINT        NULL,
    [UsuarioId]       INT           NOT NULL,
    [MotivoApertura]  VARCHAR(25)   NOT NULL,
    [ReferenciaTipo]  VARCHAR(25)   NULL,
    [ReferenciaId]    BIGINT        NULL,
    [Observacion]     NVARCHAR(200) NULL,
    [FechaHoraUtc]    DATETIME2(3)  NOT NULL CONSTRAINT [DF_ApCajon_Fecha] DEFAULT (SYSUTCDATETIME()),
    CONSTRAINT [PK_AperturasCajon] PRIMARY KEY CLUSTERED ([AperturaCajonId]),
    CONSTRAINT [FK_ApCajon_Caja] FOREIGN KEY ([CajaId]) REFERENCES [core].[Cajas]([CajaId]),
    CONSTRAINT [FK_ApCajon_Corte] FOREIGN KEY ([CorteCajaId]) REFERENCES [pos].[CortesCaja]([CorteCajaId]),
    CONSTRAINT [FK_ApCajon_Usuario] FOREIGN KEY ([UsuarioId]) REFERENCES [core].[Usuarios]([UsuarioId]),
    CONSTRAINT [CK_ApCajon_Motivo] CHECK ([MotivoApertura] IN (
        'VENTA_EFECTIVO', 'ANTICIPO_PEDIDO', 'LIQUIDACION_PEDIDO',
        'GASTO_OPERATIVO', 'RETIRO_CAJA', 'INGRESO_EXTRA', 'DEVOLUCION',
        'COMPRA_PROVEEDOR', 'CORTE_CAJA', 'MANUAL_SIN_VENTA'
    )),
    CONSTRAINT [CK_ApCajon_RefTipo] CHECK ([ReferenciaTipo] IS NULL OR [ReferenciaTipo] IN (
        'VENTA', 'ABONO_PEDIDO', 'MOVIMIENTO_CAJA', 'DEVOLUCION', 'COMPRA'
    )),
    CONSTRAINT [CK_ApCajon_ObservacionManual] CHECK (
        [MotivoApertura] <> 'MANUAL_SIN_VENTA' OR LEN(LTRIM(RTRIM(ISNULL([Observacion], N'')))) >= 3
    )
);
GO

CREATE NONCLUSTERED INDEX [IX_AperturasCajon_CajaCorteFecha]
    ON [pos].[AperturasCajon] ([CajaId], [CorteCajaId], [FechaHoraUtc]);
GO

-- 5.7 Libro Contable de Flujo de Efectivo (Ledger inmutable)
CREATE TABLE [pos].[MovimientosCaja] (
    [MovimientoCajaId]       BIGINT           IDENTITY(1,1) NOT NULL,
    [SyncId]                 UNIQUEIDENTIFIER NOT NULL CONSTRAINT [DF_MovCaja_SyncId] DEFAULT (NEWSEQUENTIALID()),
    [CajaId]                 INT              NOT NULL,
    [CorteCajaId]            BIGINT           NULL,
    [UsuarioId]              INT              NOT NULL,
    [AutorizadoPorUsuarioId] INT              NULL,
    [NaturalezaCodigo]       VARCHAR(30)      NOT NULL,
    [CategoriaMovimientoId]  INT              NULL,
    [GastoRecurrenteId]      INT              NULL,
    [Concepto]               NVARCHAR(200)    NOT NULL,
    [SaldoPrevio]            DECIMAL(12,2)    NOT NULL,
    [MontoNeto]              DECIMAL(12,2)    NOT NULL,
    [SaldoPosterior]         DECIMAL(12,2)    NOT NULL,
    [ReferenciaTipo]         VARCHAR(25)      NULL,
    [ReferenciaId]           BIGINT           NULL,
    [FechaHoraUtc]           DATETIME2(3)     NOT NULL CONSTRAINT [DF_MovCaja_Fecha] DEFAULT (SYSUTCDATETIME()),
    CONSTRAINT [PK_MovimientosCaja] PRIMARY KEY CLUSTERED ([MovimientoCajaId]),
    CONSTRAINT [FK_MovCaja_Caja] FOREIGN KEY ([CajaId]) REFERENCES [core].[Cajas]([CajaId]),
    CONSTRAINT [FK_MovCaja_Corte] FOREIGN KEY ([CorteCajaId]) REFERENCES [pos].[CortesCaja]([CorteCajaId]),
    CONSTRAINT [FK_MovCaja_Usuario] FOREIGN KEY ([UsuarioId]) REFERENCES [core].[Usuarios]([UsuarioId]),
    CONSTRAINT [FK_MovCaja_Autorizador] FOREIGN KEY ([AutorizadoPorUsuarioId]) REFERENCES [core].[Usuarios]([UsuarioId]),
    CONSTRAINT [FK_MovCaja_Naturaleza] FOREIGN KEY ([NaturalezaCodigo]) REFERENCES [pos].[NaturalezasMovimientoCaja]([NaturalezaCodigo]),
    CONSTRAINT [FK_MovCaja_CategoriaNaturaleza] FOREIGN KEY ([CategoriaMovimientoId], [NaturalezaCodigo])
        REFERENCES [pos].[CategoriasMovimientoCaja]([CategoriaMovimientoId], [NaturalezaCodigo]),
    CONSTRAINT [FK_MovCaja_GastoRecurrente] FOREIGN KEY ([GastoRecurrenteId]) REFERENCES [pos].[GastosRecurrentes]([GastoRecurrenteId]),
    CONSTRAINT [UQ_MovCaja_SyncId] UNIQUE ([SyncId]),
    CONSTRAINT [CK_MovCaja_Concepto] CHECK (LEN(LTRIM(RTRIM([Concepto]))) >= 3),
    CONSTRAINT [CK_MovCaja_MontoNoCero] CHECK ([MontoNeto] <> 0.00),
    CONSTRAINT [CK_MovCaja_IntegridadSaldo] CHECK ([SaldoPosterior] = [SaldoPrevio] + [MontoNeto]),
    CONSTRAINT [CK_MovCaja_SaldosNoNegativos] CHECK ([SaldoPrevio] >= 0.00 AND [SaldoPosterior] >= 0.00),
    CONSTRAINT [CK_MovCaja_RefTipo] CHECK ([ReferenciaTipo] IS NULL OR [ReferenciaTipo] IN (
        'VENTA', 'ABONO_PEDIDO', 'COMPRA', 'DEVOLUCION', 'GASTO_RECURRENTE', 'MANUAL'
    )),
    CONSTRAINT [CK_MovCaja_SinCategoriaEnAutomaticos] CHECK (
        [NaturalezaCodigo] IN ('GASTO_OPERATIVO', 'RETIRO_CAJA', 'INGRESO_EXTRA')
        OR [CategoriaMovimientoId] IS NULL
    ),
    CONSTRAINT [CK_MovCaja_RecurrenteSoloGasto] CHECK (
        [GastoRecurrenteId] IS NULL OR [NaturalezaCodigo] = 'GASTO_OPERATIVO'
    )
);
GO

CREATE NONCLUSTERED INDEX [IX_MovimientosCaja_CajaCorteFecha]
    ON [pos].[MovimientosCaja] ([CajaId], [CorteCajaId], [FechaHoraUtc]);
GO

CREATE NONCLUSTERED INDEX [IX_MovimientosCaja_Categoria]
    ON [pos].[MovimientosCaja] ([CategoriaMovimientoId])
    WHERE [CategoriaMovimientoId] IS NOT NULL;
GO

CREATE NONCLUSTERED INDEX [IX_MovimientosCaja_GastoRecurrente]
    ON [pos].[MovimientosCaja] ([GastoRecurrenteId], [FechaHoraUtc] DESC)
    WHERE [GastoRecurrenteId] IS NOT NULL;
GO

-- 5.8 Compras a Proveedores (Recepción real de mercancía)
CREATE TABLE [pos].[Compras] (
    [CompraId]        BIGINT           IDENTITY(1,1) NOT NULL,
    [SyncId]          UNIQUEIDENTIFIER NOT NULL CONSTRAINT [DF_Compras_SyncId] DEFAULT (NEWSEQUENTIALID()),
    [SucursalId]      INT              NOT NULL,
    [ProveedorId]     INT              NOT NULL,
    [OrdenCompraId]   BIGINT           NULL,
    [CajaId]          INT              NULL,
    [CorteCajaId]     BIGINT           NULL,
    [UsuarioId]       INT              NOT NULL,
    [FolioDocumento]  VARCHAR(40)      NULL,
    [TotalCompra]     DECIMAL(12,2)    NOT NULL,
    [PagadaDesdeCaja] BIT              NOT NULL CONSTRAINT [DF_Compras_Caja] DEFAULT (0),
    [Estado]          VARCHAR(15)      NOT NULL CONSTRAINT [DF_Compras_Estado] DEFAULT ('REGISTRADA'),
    [FechaCompraUtc]  DATETIME2(0)     NOT NULL CONSTRAINT [DF_Compras_Fecha] DEFAULT (SYSUTCDATETIME()),
    [Notas]           NVARCHAR(300)    NULL,
    CONSTRAINT [PK_Compras] PRIMARY KEY CLUSTERED ([CompraId]),
    CONSTRAINT [FK_Compras_Sucursales] FOREIGN KEY ([SucursalId]) REFERENCES [core].[Sucursales]([SucursalId]),
    CONSTRAINT [FK_Compras_Proveedores] FOREIGN KEY ([ProveedorId]) REFERENCES [prov].[Proveedores]([ProveedorId]),
    CONSTRAINT [FK_Compras_OrdenCompra] FOREIGN KEY ([OrdenCompraId]) REFERENCES [prov].[OrdenesCompra]([OrdenCompraId]),
    CONSTRAINT [FK_Compras_Cajas] FOREIGN KEY ([CajaId]) REFERENCES [core].[Cajas]([CajaId]),
    CONSTRAINT [FK_Compras_CorteCaja] FOREIGN KEY ([CorteCajaId]) REFERENCES [pos].[CortesCaja]([CorteCajaId]),
    CONSTRAINT [FK_Compras_Usuarios] FOREIGN KEY ([UsuarioId]) REFERENCES [core].[Usuarios]([UsuarioId]),
    CONSTRAINT [UQ_Compras_SyncId] UNIQUE ([SyncId]),
    CONSTRAINT [CK_Compras_Total] CHECK ([TotalCompra] >= 0.00),
    CONSTRAINT [CK_Compras_Estado] CHECK ([Estado] IN ('REGISTRADA', 'CANCELADA')),
    CONSTRAINT [CK_Compras_PagoCaja] CHECK ([PagadaDesdeCaja] = 0 OR [CajaId] IS NOT NULL)
);
GO

-- 5.9 Detalle de Compras
CREATE TABLE [pos].[DetalleCompras] (
    [DetalleCompraId] BIGINT        IDENTITY(1,1) NOT NULL,
    [CompraId]        BIGINT        NOT NULL,
    [CodigoProducto]  VARCHAR(50)   NOT NULL,
    [Cantidad]        DECIMAL(12,3) NOT NULL,
    [CostoUnitario]   DECIMAL(12,2) NOT NULL,
    [Subtotal]        AS (CAST([Cantidad] * [CostoUnitario] AS DECIMAL(14,2))) PERSISTED,
    CONSTRAINT [PK_DetalleCompras] PRIMARY KEY CLUSTERED ([DetalleCompraId]),
    CONSTRAINT [FK_DetCompras_Compra] FOREIGN KEY ([CompraId]) REFERENCES [pos].[Compras]([CompraId]),
    CONSTRAINT [FK_DetCompras_Prod] FOREIGN KEY ([CodigoProducto]) REFERENCES [inv].[Productos]([CodigoProducto]),
    CONSTRAINT [CK_DetCompras_Valores] CHECK ([Cantidad] > 0 AND [CostoUnitario] >= 0.00)
);
GO

-- 5.10 Ventas Regulares de Mostrador
CREATE TABLE [pos].[Ventas] (
    [VentaId]               BIGINT           IDENTITY(1,1) NOT NULL,
    [SyncId]                UNIQUEIDENTIFIER NOT NULL CONSTRAINT [DF_Ventas_SyncId] DEFAULT (NEWSEQUENTIALID()),
    [SucursalId]            INT              NOT NULL,
    [CajaId]                INT              NOT NULL,
    [CorteCajaId]           BIGINT           NULL,
    [UsuarioId]             INT              NOT NULL,
    [FolioVenta]            VARCHAR(30)      NOT NULL,
    [SubtotalBruto]         DECIMAL(12,2)    NOT NULL,
    [DescuentoRapidoGlobal] DECIMAL(12,2)    NOT NULL CONSTRAINT [DF_Ventas_DescRap] DEFAULT (0.00),
    [DescuentoPromociones]  DECIMAL(12,2)    NOT NULL CONSTRAINT [DF_Ventas_DescPromo] DEFAULT (0.00),
    [TotalVenta]            AS ([SubtotalBruto] - [DescuentoRapidoGlobal] - [DescuentoPromociones]) PERSISTED,
    [Estado]                VARCHAR(20)      NOT NULL CONSTRAINT [DF_Ventas_Estado] DEFAULT ('COMPLETADA'),
    [FechaHoraUtc]          DATETIME2(0)     NOT NULL CONSTRAINT [DF_Ventas_Fecha] DEFAULT (SYSUTCDATETIME()),
    [MotivoCancelacion]     NVARCHAR(200)    NULL,
    CONSTRAINT [PK_Ventas] PRIMARY KEY CLUSTERED ([VentaId]),
    CONSTRAINT [FK_Ventas_Sucursales] FOREIGN KEY ([SucursalId]) REFERENCES [core].[Sucursales]([SucursalId]),
    CONSTRAINT [FK_Ventas_Cajas] FOREIGN KEY ([CajaId]) REFERENCES [core].[Cajas]([CajaId]),
    CONSTRAINT [FK_Ventas_CorteCaja] FOREIGN KEY ([CorteCajaId]) REFERENCES [pos].[CortesCaja]([CorteCajaId]),
    CONSTRAINT [FK_Ventas_Usuarios] FOREIGN KEY ([UsuarioId]) REFERENCES [core].[Usuarios]([UsuarioId]),
    CONSTRAINT [UQ_Ventas_SyncId] UNIQUE ([SyncId]),
    CONSTRAINT [UQ_Ventas_SucursalFolio] UNIQUE ([SucursalId], [FolioVenta]),
    CONSTRAINT [CK_Ventas_Montos] CHECK (
        [SubtotalBruto] >= 0.00 AND
        [DescuentoRapidoGlobal] >= 0.00 AND
        [DescuentoPromociones] >= 0.00 AND
        ([SubtotalBruto] - [DescuentoRapidoGlobal] - [DescuentoPromociones]) >= 0.00
    ),
    CONSTRAINT [CK_Ventas_Estado] CHECK ([Estado] IN ('COMPLETADA', 'DEVUELTA_PARCIAL', 'DEVUELTA_TOTAL', 'CANCELADA')),
    CONSTRAINT [CK_Ventas_Cancelacion] CHECK ([Estado] <> 'CANCELADA' OR [MotivoCancelacion] IS NOT NULL)
);
GO

CREATE NONCLUSTERED INDEX [IX_Ventas_CajaCorte]
    ON [pos].[Ventas] ([CajaId], [CorteCajaId], [FechaHoraUtc]);
GO

CREATE NONCLUSTERED INDEX [IX_Ventas_SucursalFecha]
    ON [pos].[Ventas] ([SucursalId], [FechaHoraUtc] DESC)
    INCLUDE ([Estado], [TotalVenta]);
GO

-- 5.11 Detalle de Ventas (Con snapshot histórico de costo y precio)
CREATE TABLE [pos].[DetalleVentas] (
    [DetalleVentaId]         BIGINT        IDENTITY(1,1) NOT NULL,
    [VentaId]                BIGINT        NOT NULL,
    [CodigoProducto]         VARCHAR(50)   NOT NULL,
    [Cantidad]               DECIMAL(12,3) NOT NULL,
    [CostoUnitarioHistorico] DECIMAL(12,2) NOT NULL,
    [PrecioUnitarioCobrado]  DECIMAL(12,2) NOT NULL,
    [DescuentoRapidoItem]    DECIMAL(12,2) NOT NULL CONSTRAINT [DF_DetVen_DescRap] DEFAULT (0.00),
    [DescuentoPromoItem]     DECIMAL(12,2) NOT NULL CONSTRAINT [DF_DetVen_DescPromo] DEFAULT (0.00),
    [EsProductoRegalo]       BIT           NOT NULL CONSTRAINT [DF_DetVen_Regalo] DEFAULT (0),
    [SubtotalNeto]           AS (CAST(([Cantidad] * [PrecioUnitarioCobrado]) - [DescuentoRapidoItem] - [DescuentoPromoItem] AS DECIMAL(14,2))) PERSISTED,
    CONSTRAINT [PK_DetalleVentas] PRIMARY KEY CLUSTERED ([DetalleVentaId]),
    CONSTRAINT [FK_DetVen_Ventas] FOREIGN KEY ([VentaId]) REFERENCES [pos].[Ventas]([VentaId]),
    CONSTRAINT [FK_DetVen_Productos] FOREIGN KEY ([CodigoProducto]) REFERENCES [inv].[Productos]([CodigoProducto]),
    CONSTRAINT [CK_DetVen_Valores] CHECK (
        [Cantidad] > 0 AND
        [CostoUnitarioHistorico] >= 0.00 AND
        [PrecioUnitarioCobrado] >= 0.00 AND
        [DescuentoRapidoItem] >= 0.00 AND
        [DescuentoPromoItem] >= 0.00 AND
        (([Cantidad] * [PrecioUnitarioCobrado]) - [DescuentoRapidoItem] - [DescuentoPromoItem]) >= 0.00
    )
);
GO

-- 5.12 Pagos de Ventas (Bloqueo estricto si efectivo recibido < monto)
CREATE TABLE [pos].[PagosVenta] (
    [PagoVentaId]       BIGINT        IDENTITY(1,1) NOT NULL,
    [VentaId]           BIGINT        NOT NULL,
    [MetodoPagoCodigo]  VARCHAR(20)   NOT NULL,
    [MontoAplicado]     DECIMAL(12,2) NOT NULL,
    [MontoRecibido]     DECIMAL(12,2) NULL,
    [CambioEntregado]   DECIMAL(12,2) NOT NULL CONSTRAINT [DF_PagVen_Cambio] DEFAULT (0.00),
    [ReferenciaExterna] VARCHAR(100)  NULL,
    [FechaPagoUtc]      DATETIME2(0)  NOT NULL CONSTRAINT [DF_PagVen_Fecha] DEFAULT (SYSUTCDATETIME()),
    CONSTRAINT [PK_PagosVenta] PRIMARY KEY CLUSTERED ([PagoVentaId]),
    CONSTRAINT [FK_PagVen_Ventas] FOREIGN KEY ([VentaId]) REFERENCES [pos].[Ventas]([VentaId]),
    CONSTRAINT [FK_PagVen_Metodo] FOREIGN KEY ([MetodoPagoCodigo]) REFERENCES [pos].[MetodosPago]([MetodoPagoCodigo]),
    CONSTRAINT [CK_PagVen_MontoPositivo] CHECK ([MontoAplicado] > 0.00 AND [CambioEntregado] >= 0.00),
    CONSTRAINT [CK_PagVen_EfectivoRecibido] CHECK (
        ([MetodoPagoCodigo] = 'EFECTIVO' AND [MontoRecibido] IS NOT NULL AND [MontoRecibido] >= [MontoAplicado] AND [CambioEntregado] = [MontoRecibido] - [MontoAplicado])
        OR
        ([MetodoPagoCodigo] <> 'EFECTIVO' AND [MontoRecibido] IS NULL AND [CambioEntregado] = 0.00)
    )
);
GO

-- 5.13 Clientes (3FN para Pedidos con Anticipo y Saldo Contra Entrega)
CREATE TABLE [pos].[Clientes] (
    [ClienteId]        INT              IDENTITY(1,1) NOT NULL,
    [SyncId]           UNIQUEIDENTIFIER NOT NULL CONSTRAINT [DF_Clientes_SyncId] DEFAULT (NEWSEQUENTIALID()),
    [NegocioId]        INT              NOT NULL,
    [NombreCompleto]   NVARCHAR(120)    NOT NULL,
    [TelefonoContacto] VARCHAR(20)      NOT NULL,
    [Notas]            NVARCHAR(250)    NULL,
    [FechaCreacionUtc] DATETIME2(0)     NOT NULL CONSTRAINT [DF_Clientes_Creado] DEFAULT (SYSUTCDATETIME()),
    CONSTRAINT [PK_Clientes] PRIMARY KEY CLUSTERED ([ClienteId]),
    CONSTRAINT [FK_Clientes_Negocios] FOREIGN KEY ([NegocioId]) REFERENCES [core].[Negocios]([NegocioId]),
    CONSTRAINT [UQ_Clientes_SyncId] UNIQUE ([SyncId]),
    CONSTRAINT [CK_Clientes_Nombre] CHECK (LEN(LTRIM(RTRIM([NombreCompleto]))) >= 2),
    CONSTRAINT [CK_Clientes_Telefono] CHECK (LEN(LTRIM(RTRIM([TelefonoContacto]))) >= 7)
);
GO

-- 5.14 Pedidos de Clientes (Modalidad Anticipo y Saldo Contra Entrega)
CREATE TABLE [pos].[PedidosClientes] (
    [PedidoClienteId]       BIGINT           IDENTITY(1,1) NOT NULL,
    [SyncId]                UNIQUEIDENTIFIER NOT NULL CONSTRAINT [DF_PedCli_SyncId] DEFAULT (NEWSEQUENTIALID()),
    [SucursalId]            INT              NOT NULL,
    [ClienteId]             INT              NOT NULL,
    [UsuarioRegistroId]     INT              NOT NULL,
    [UsuarioEntregaId]      INT              NULL,
    [FolioPedido]           VARCHAR(30)      NOT NULL,
    [SubtotalBruto]         DECIMAL(12,2)    NOT NULL,
    [DescuentoRapidoGlobal] DECIMAL(12,2)    NOT NULL CONSTRAINT [DF_PedCli_DescRap] DEFAULT (0.00),
    [DescuentoPromociones]  DECIMAL(12,2)    NOT NULL CONSTRAINT [DF_PedCli_DescPromo] DEFAULT (0.00),
    [TotalPedido]           AS ([SubtotalBruto] - [DescuentoRapidoGlobal] - [DescuentoPromociones]) PERSISTED,
    [FechaCreacionUtc]      DATETIME2(0)     NOT NULL CONSTRAINT [DF_PedCli_FecCre] DEFAULT (SYSUTCDATETIME()),
    [FechaEstimadaEntrega]  DATE             NOT NULL,
    [FechaEntregaRealUtc]   DATETIME2(0)     NULL,
    [Estado]                VARCHAR(25)      NOT NULL CONSTRAINT [DF_PedCli_Estado] DEFAULT ('PENDIENTE'),
    [Observaciones]         NVARCHAR(300)    NULL,
    CONSTRAINT [PK_PedidosClientes] PRIMARY KEY CLUSTERED ([PedidoClienteId]),
    CONSTRAINT [FK_PedCli_Sucursales] FOREIGN KEY ([SucursalId]) REFERENCES [core].[Sucursales]([SucursalId]),
    CONSTRAINT [FK_PedCli_Clientes] FOREIGN KEY ([ClienteId]) REFERENCES [pos].[Clientes]([ClienteId]),
    CONSTRAINT [FK_PedCli_UsrReg] FOREIGN KEY ([UsuarioRegistroId]) REFERENCES [core].[Usuarios]([UsuarioId]),
    CONSTRAINT [FK_PedCli_UsrEnt] FOREIGN KEY ([UsuarioEntregaId]) REFERENCES [core].[Usuarios]([UsuarioId]),
    CONSTRAINT [UQ_PedCli_SyncId] UNIQUE ([SyncId]),
    CONSTRAINT [UQ_PedCli_SucursalFolio] UNIQUE ([SucursalId], [FolioPedido]),
    CONSTRAINT [CK_PedCli_Montos] CHECK (
        [SubtotalBruto] >= 0.00 AND
        [DescuentoRapidoGlobal] >= 0.00 AND
        [DescuentoPromociones] >= 0.00 AND
        ([SubtotalBruto] - [DescuentoRapidoGlobal] - [DescuentoPromociones]) > 0.00
    ),
    CONSTRAINT [CK_PedCli_Estado] CHECK ([Estado] IN ('PENDIENTE', 'LIQUIDADO_POR_ENTREGAR', 'ENTREGADO', 'CANCELADO')),
    CONSTRAINT [CK_PedCli_CoherenciaEntrega] CHECK (
        ([Estado] = 'ENTREGADO' AND [FechaEntregaRealUtc] IS NOT NULL AND [UsuarioEntregaId] IS NOT NULL)
        OR
        ([Estado] <> 'ENTREGADO' AND [FechaEntregaRealUtc] IS NULL)
    )
);
GO

CREATE NONCLUSTERED INDEX [IX_PedidosClientes_SucursalEstadoFecha]
    ON [pos].[PedidosClientes] ([SucursalId], [Estado], [FechaEstimadaEntrega]);
GO

-- 5.15 Detalle de Pedidos de Clientes
CREATE TABLE [pos].[DetallePedidosClientes] (
    [DetallePedidoId]        BIGINT        IDENTITY(1,1) NOT NULL,
    [PedidoClienteId]        BIGINT        NOT NULL,
    [CodigoProducto]         VARCHAR(50)   NOT NULL,
    [Cantidad]               DECIMAL(12,3) NOT NULL,
    [CostoUnitarioHistorico] DECIMAL(12,2) NOT NULL,
    [PrecioUnitarioCobrado]  DECIMAL(12,2) NOT NULL,
    [DescuentoRapidoItem]    DECIMAL(12,2) NOT NULL CONSTRAINT [DF_DetPed_DescRap] DEFAULT (0.00),
    [DescuentoPromoItem]     DECIMAL(12,2) NOT NULL CONSTRAINT [DF_DetPed_DescPromo] DEFAULT (0.00),
    [SubtotalNeto]           AS (CAST(([Cantidad] * [PrecioUnitarioCobrado]) - [DescuentoRapidoItem] - [DescuentoPromoItem] AS DECIMAL(14,2))) PERSISTED,
    CONSTRAINT [PK_DetallePedidosClientes] PRIMARY KEY CLUSTERED ([DetallePedidoId]),
    CONSTRAINT [FK_DetPed_Pedido] FOREIGN KEY ([PedidoClienteId]) REFERENCES [pos].[PedidosClientes]([PedidoClienteId]),
    CONSTRAINT [FK_DetPed_Producto] FOREIGN KEY ([CodigoProducto]) REFERENCES [inv].[Productos]([CodigoProducto]),
    CONSTRAINT [CK_DetPed_Valores] CHECK (
        [Cantidad] > 0 AND
        [CostoUnitarioHistorico] >= 0.00 AND
        [PrecioUnitarioCobrado] >= 0.00 AND
        [DescuentoRapidoItem] >= 0.00 AND
        [DescuentoPromoItem] >= 0.00 AND
        (([Cantidad] * [PrecioUnitarioCobrado]) - [DescuentoRapidoItem] - [DescuentoPromoItem]) >= 0.00
    )
);
GO

-- 5.16 Abonos de Pedidos (Anticipo, abonos parciales y liquidación por caja y corte)
CREATE TABLE [pos].[AbonosPedidoCliente] (
    [AbonoPedidoId]     BIGINT        IDENTITY(1,1) NOT NULL,
    [PedidoClienteId]   BIGINT        NOT NULL,
    [CajaId]            INT           NOT NULL,
    [CorteCajaId]       BIGINT        NULL,
    [UsuarioId]         INT           NOT NULL,
    [MetodoPagoCodigo]  VARCHAR(20)   NOT NULL,
    [TipoAbono]         VARCHAR(15)   NOT NULL,
    [MontoAbonado]      DECIMAL(12,2) NOT NULL,
    [MontoRecibido]     DECIMAL(12,2) NULL,
    [CambioEntregado]   DECIMAL(12,2) NOT NULL CONSTRAINT [DF_Abono_Cambio] DEFAULT (0.00),
    [ReferenciaExterna] VARCHAR(100)  NULL,
    [FechaAbonoUtc]     DATETIME2(0)  NOT NULL CONSTRAINT [DF_Abono_Fecha] DEFAULT (SYSUTCDATETIME()),
    CONSTRAINT [PK_AbonosPedidoCliente] PRIMARY KEY CLUSTERED ([AbonoPedidoId]),
    CONSTRAINT [FK_Abono_Pedido] FOREIGN KEY ([PedidoClienteId]) REFERENCES [pos].[PedidosClientes]([PedidoClienteId]),
    CONSTRAINT [FK_Abono_Caja] FOREIGN KEY ([CajaId]) REFERENCES [core].[Cajas]([CajaId]),
    CONSTRAINT [FK_Abono_Corte] FOREIGN KEY ([CorteCajaId]) REFERENCES [pos].[CortesCaja]([CorteCajaId]),
    CONSTRAINT [FK_Abono_Usuario] FOREIGN KEY ([UsuarioId]) REFERENCES [core].[Usuarios]([UsuarioId]),
    CONSTRAINT [FK_Abono_Metodo] FOREIGN KEY ([MetodoPagoCodigo]) REFERENCES [pos].[MetodosPago]([MetodoPagoCodigo]),
    CONSTRAINT [CK_Abono_Tipo] CHECK ([TipoAbono] IN ('ANTICIPO', 'ABONO_PARCIAL', 'LIQUIDACION')),
    CONSTRAINT [CK_Abono_Monto] CHECK ([MontoAbonado] > 0.00 AND [CambioEntregado] >= 0.00),
    CONSTRAINT [CK_Abono_EfectivoRecibido] CHECK (
        ([MetodoPagoCodigo] = 'EFECTIVO' AND [MontoRecibido] IS NOT NULL AND [MontoRecibido] >= [MontoAbonado] AND [CambioEntregado] = [MontoRecibido] - [MontoAbonado])
        OR
        ([MetodoPagoCodigo] <> 'EFECTIVO' AND [MontoRecibido] IS NULL AND [CambioEntregado] = 0.00)
    )
);
GO

-- 5.17 Historial Auditable de Promociones Aplicadas (en Ventas o Pedidos)
CREATE TABLE [promo].[HistorialAplicaciones] (
    [HistorialPromoId]        BIGINT        IDENTITY(1,1) NOT NULL,
    [PromocionId]             INT           NOT NULL,
    [VentaId]                 BIGINT        NULL,
    [PedidoClienteId]         BIGINT        NULL,
    [NombrePromocionSnapshot] NVARCHAR(120) NOT NULL,
    [TipoPromocionSnapshot]   VARCHAR(20)   NOT NULL,
    [MontoDescontado]         DECIMAL(12,2) NOT NULL,
    [FechaAplicacionUtc]      DATETIME2(0)  NOT NULL CONSTRAINT [DF_HistPromo_Fecha] DEFAULT (SYSUTCDATETIME()),
    CONSTRAINT [PK_HistorialAplicaciones] PRIMARY KEY CLUSTERED ([HistorialPromoId]),
    CONSTRAINT [FK_HistPromo_Promocion] FOREIGN KEY ([PromocionId]) REFERENCES [promo].[Promociones]([PromocionId]),
    CONSTRAINT [FK_HistPromo_Venta] FOREIGN KEY ([VentaId]) REFERENCES [pos].[Ventas]([VentaId]),
    CONSTRAINT [FK_HistPromo_Pedido] FOREIGN KEY ([PedidoClienteId]) REFERENCES [pos].[PedidosClientes]([PedidoClienteId]),
    CONSTRAINT [CK_HistPromo_Monto] CHECK ([MontoDescontado] >= 0.00),
    CONSTRAINT [CK_HistPromo_OrigenExclusivo] CHECK (
        ([VentaId] IS NOT NULL AND [PedidoClienteId] IS NULL) OR
        ([VentaId] IS NULL AND [PedidoClienteId] IS NOT NULL)
    )
);
GO

-- 5.18 Devoluciones Unificadas (Clientes y Proveedores)
CREATE TABLE [pos].[Devoluciones] (
    [DevolucionId]       BIGINT           IDENTITY(1,1) NOT NULL,
    [SyncId]             UNIQUEIDENTIFIER NOT NULL CONSTRAINT [DF_Dev_SyncId] DEFAULT (NEWSEQUENTIALID()),
    [SucursalId]         INT              NOT NULL,
    [CajaId]             INT              NULL,
    [CorteCajaId]        BIGINT           NULL,
    [UsuarioId]          INT              NOT NULL,
    [TipoDevolucion]     VARCHAR(20)      NOT NULL,
    [VentaId]            BIGINT           NULL,
    [PedidoClienteId]    BIGINT           NULL,
    [CompraId]           BIGINT           NULL,
    [MontoReembolsado]   DECIMAL(12,2)    NOT NULL,
    [AfectaCajaEfectivo] BIT              NOT NULL CONSTRAINT [DF_Dev_Caja] DEFAULT (1),
    [Motivo]             NVARCHAR(250)    NOT NULL,
    [FechaDevolucionUtc] DATETIME2(0)     NOT NULL CONSTRAINT [DF_Dev_Fecha] DEFAULT (SYSUTCDATETIME()),
    CONSTRAINT [PK_Devoluciones] PRIMARY KEY CLUSTERED ([DevolucionId]),
    CONSTRAINT [FK_Dev_Sucursales] FOREIGN KEY ([SucursalId]) REFERENCES [core].[Sucursales]([SucursalId]),
    CONSTRAINT [FK_Dev_Caja] FOREIGN KEY ([CajaId]) REFERENCES [core].[Cajas]([CajaId]),
    CONSTRAINT [FK_Dev_Corte] FOREIGN KEY ([CorteCajaId]) REFERENCES [pos].[CortesCaja]([CorteCajaId]),
    CONSTRAINT [FK_Dev_Usuario] FOREIGN KEY ([UsuarioId]) REFERENCES [core].[Usuarios]([UsuarioId]),
    CONSTRAINT [FK_Dev_Venta] FOREIGN KEY ([VentaId]) REFERENCES [pos].[Ventas]([VentaId]),
    CONSTRAINT [FK_Dev_Pedido] FOREIGN KEY ([PedidoClienteId]) REFERENCES [pos].[PedidosClientes]([PedidoClienteId]),
    CONSTRAINT [FK_Dev_Compra] FOREIGN KEY ([CompraId]) REFERENCES [pos].[Compras]([CompraId]),
    CONSTRAINT [UQ_Dev_SyncId] UNIQUE ([SyncId]),
    CONSTRAINT [CK_Dev_Monto] CHECK ([MontoReembolsado] >= 0.00),
    CONSTRAINT [CK_Dev_CajaRequerida] CHECK ([AfectaCajaEfectivo] = 0 OR [CajaId] IS NOT NULL),
    CONSTRAINT [CK_Dev_OrigenExclusivo] CHECK (
        ([TipoDevolucion] = 'CLIENTE_VENTA'  AND [VentaId] IS NOT NULL AND [PedidoClienteId] IS NULL AND [CompraId] IS NULL) OR
        ([TipoDevolucion] = 'CLIENTE_PEDIDO' AND [PedidoClienteId] IS NOT NULL AND [VentaId] IS NULL AND [CompraId] IS NULL) OR
        ([TipoDevolucion] = 'PROVEEDOR'      AND [CompraId] IS NOT NULL AND [VentaId] IS NULL AND [PedidoClienteId] IS NULL)
    )
);
GO

-- 5.19 Detalle de Devoluciones
CREATE TABLE [pos].[DetalleDevoluciones] (
    [DetalleDevolucionId] BIGINT        IDENTITY(1,1) NOT NULL,
    [DevolucionId]        BIGINT        NOT NULL,
    [CodigoProducto]      VARCHAR(50)   NOT NULL,
    [Cantidad]            DECIMAL(12,3) NOT NULL,
    [MontoUnitario]       DECIMAL(12,2) NOT NULL,
    [ReingresaInventario] BIT           NOT NULL CONSTRAINT [DF_DetDev_Reingresa] DEFAULT (1),
    [Subtotal]            AS (CAST([Cantidad] * [MontoUnitario] AS DECIMAL(14,2))) PERSISTED,
    CONSTRAINT [PK_DetalleDevoluciones] PRIMARY KEY CLUSTERED ([DetalleDevolucionId]),
    CONSTRAINT [FK_DetDev_Devolucion] FOREIGN KEY ([DevolucionId]) REFERENCES [pos].[Devoluciones]([DevolucionId]),
    CONSTRAINT [FK_DetDev_Producto] FOREIGN KEY ([CodigoProducto]) REFERENCES [inv].[Productos]([CodigoProducto]),
    CONSTRAINT [CK_DetDev_Valores] CHECK ([Cantidad] > 0 AND [MontoUnitario] >= 0.00)
);
GO

/* ============================================================================
   6. ESQUEMA [mp]: Integración Mercado Pago Point Smart (OAuth 2.0 + PKCE + Orders API)
   ============================================================================ */

-- 6.1 Sesiones temporales OAuth 2.0 + PKCE (PK Natural: StateToken)
CREATE TABLE [mp].[OAuthSesiones] (
    [StateToken]          CHAR(64)         NOT NULL,
    [SessionId]           UNIQUEIDENTIFIER NOT NULL CONSTRAINT [DF_MpOAuth_SessionId] DEFAULT (NEWSEQUENTIALID()),
    [NegocioId]           INT              NOT NULL,
    [SucursalId]          INT              NOT NULL,
    [UsuarioId]           INT              NOT NULL,
    [RedirectUri]         NVARCHAR(500)    NOT NULL CONSTRAINT [DF_MpOAuth_RedirectUri] DEFAULT (N''),
    [CodeVerifierCifrado] VARBINARY(MAX)   NOT NULL,
    [AlgoritmoCifrado]    VARCHAR(30)      NOT NULL CONSTRAINT [DF_MpOAuth_Alg] DEFAULT ('AES256-GCM'),
    [KeyVersion]          VARCHAR(40)      NOT NULL CONSTRAINT [DF_MpOAuth_KeyVer] DEFAULT ('v1'),
    [EquipoOrigen]        NVARCHAR(100)    NULL,
    [MpUserIdResultado]   BIGINT           NULL,
    [CodigoError]         VARCHAR(60)      NULL,
    [MensajeError]        NVARCHAR(300)    NULL,
    [Estado]              VARCHAR(15)      NOT NULL CONSTRAINT [DF_MpOAuth_Estado] DEFAULT ('PENDIENTE'),
    [FechaCreacionUtc]    DATETIME2(0)     NOT NULL CONSTRAINT [DF_MpOAuth_Cre] DEFAULT (SYSUTCDATETIME()),
    [FechaExpiracionUtc]  DATETIME2(0)     NOT NULL,
    [FechaCompletadoUtc]  DATETIME2(0)     NULL,
    CONSTRAINT [PK_MpOAuthSesiones] PRIMARY KEY CLUSTERED ([StateToken]),
    CONSTRAINT [FK_MpOAuth_Negocio] FOREIGN KEY ([NegocioId]) REFERENCES [core].[Negocios]([NegocioId]),
    CONSTRAINT [FK_MpOAuth_Sucursal] FOREIGN KEY ([SucursalId]) REFERENCES [core].[Sucursales]([SucursalId]),
    CONSTRAINT [FK_MpOAuth_Usuario] FOREIGN KEY ([UsuarioId]) REFERENCES [core].[Usuarios]([UsuarioId]),
    CONSTRAINT [CK_MpOAuth_Estado] CHECK ([Estado] IN ('PENDIENTE', 'PROCESANDO', 'COMPLETADA', 'EXPIRADA', 'CANCELADA', 'ERROR')),
    CONSTRAINT [CK_MpOAuth_Vigencia] CHECK ([FechaExpiracionUtc] > [FechaCreacionUtc])
);
GO

CREATE UNIQUE NONCLUSTERED INDEX [UQ_MpOAuthSesiones_SessionId]
    ON [mp].[OAuthSesiones] ([SessionId]);
GO

-- 6.2 Cuentas Mercado Pago Vinculadas (PK Natural: MpUserId)
CREATE TABLE [mp].[CuentasVinculadas] (
    [MpUserId]                BIGINT         NOT NULL,
    [NegocioId]               INT            NOT NULL,
    [VinculadoPorUsuarioId]   INT            NOT NULL,
    [CorreoCuentaMp]          NVARCHAR(150)  NULL,
    [NombreTitularMp]         NVARCHAR(150)  NULL,
    [SiteId]                  VARCHAR(10)    NULL,
    [PublicKey]               VARCHAR(120)   NULL,
    [LiveMode]                BIT            NOT NULL CONSTRAINT [DF_MpCta_LiveMode] DEFAULT (0),
    [AccessTokenCifrado]      VARBINARY(MAX) NOT NULL,
    [RefreshTokenCifrado]     VARBINARY(MAX) NOT NULL,
    [AlgoritmoCifrado]        VARCHAR(30)    NOT NULL CONSTRAINT [DF_MpCta_Alg] DEFAULT ('AES256-GCM'),
    [KeyVersion]              VARCHAR(40)    NOT NULL CONSTRAINT [DF_MpCta_KeyVer] DEFAULT ('v1'),
    [TokenExpiraEnUtc]        DATETIME2(0)   NOT NULL,
    [RefreshTokenExpiraEnUtc] DATETIME2(0)   NULL,
    [ScopeAutorizado]         NVARCHAR(250)  NULL,
    [EstadoVinculacion]       VARCHAR(30)    NOT NULL CONSTRAINT [DF_MpCta_Estado] DEFAULT ('ACTIVA'),
    [FechaAutorizacionUtc]    DATETIME2(0)   NOT NULL CONSTRAINT [DF_MpCta_FecAut] DEFAULT (SYSUTCDATETIME()),
    [UltimoRefreshUtc]        DATETIME2(0)   NULL,
    [FechaRevocacionUtc]      DATETIME2(0)   NULL,
    [IntentosRefreshFallidos] TINYINT        NOT NULL CONSTRAINT [DF_MpCta_RefFail] DEFAULT (0),
    [UltimoErrorRefresh]      NVARCHAR(300)  NULL,
    [FechaVinculacionUtc]     DATETIME2(0)   NOT NULL CONSTRAINT [DF_MpCta_Fecha] DEFAULT (SYSUTCDATETIME()),
    CONSTRAINT [PK_MpCuentasVinculadas] PRIMARY KEY CLUSTERED ([MpUserId]),
    CONSTRAINT [FK_MpCta_Negocio] FOREIGN KEY ([NegocioId]) REFERENCES [core].[Negocios]([NegocioId]),
    CONSTRAINT [FK_MpCta_Usuario] FOREIGN KEY ([VinculadoPorUsuarioId]) REFERENCES [core].[Usuarios]([UsuarioId]),
    CONSTRAINT [CK_MpCta_Estado] CHECK ([EstadoVinculacion] IN (
        'ACTIVA', 'POR_EXPIRAR', 'TOKEN_EXPIRADO',
        'PENDIENTE_REAUTORIZACION', 'REVOCADA', 'DESVINCULADA', 'ERROR'
    )),
    CONSTRAINT [CK_MpCta_TokensNoVacios] CHECK (DATALENGTH([AccessTokenCifrado]) > 0 AND DATALENGTH([RefreshTokenCifrado]) > 0)
);
GO

CREATE UNIQUE NONCLUSTERED INDEX [UX_MpCuentasVinculadas_UnaActivaPorNegocio]
    ON [mp].[CuentasVinculadas] ([NegocioId])
    WHERE [EstadoVinculacion] = 'ACTIVA';
GO

-- 6.3 Sucursales de Mercado Pago (Stores - 3FN)
CREATE TABLE [mp].[SucursalesMp] (
    [StoreIdMp]             VARCHAR(64)   NOT NULL,
    [MpUserId]              BIGINT        NOT NULL,
    [SucursalId]            INT           NOT NULL,
    [ExternalStoreId]       VARCHAR(64)   NOT NULL,
    [NombreStoreMp]         NVARCHAR(120) NOT NULL,
    [Activo]                BIT           NOT NULL CONSTRAINT [DF_MpStore_Activo] DEFAULT (1),
    [FechaCreacionUtc]      DATETIME2(0)  NOT NULL CONSTRAINT [DF_MpStore_Cre] DEFAULT (SYSUTCDATETIME()),
    [FechaActualizacionUtc] DATETIME2(0)  NOT NULL CONSTRAINT [DF_MpStore_Act] DEFAULT (SYSUTCDATETIME()),
    CONSTRAINT [PK_MpSucursalesMp] PRIMARY KEY CLUSTERED ([StoreIdMp]),
    CONSTRAINT [FK_MpStore_Cuenta] FOREIGN KEY ([MpUserId]) REFERENCES [mp].[CuentasVinculadas]([MpUserId]),
    CONSTRAINT [FK_MpStore_Sucursal] FOREIGN KEY ([SucursalId]) REFERENCES [core].[Sucursales]([SucursalId]),
    CONSTRAINT [UQ_MpStore_CuentaExternal] UNIQUE ([MpUserId], [ExternalStoreId]),
    CONSTRAINT [UQ_MpStore_CuentaSucursal] UNIQUE ([MpUserId], [SucursalId])
);
GO

-- 6.4 Cajas / Puntos de Venta de Mercado Pago (POS - 3FN con QR)
CREATE TABLE [mp].[CajasPosMp] (
    [PosIdMp]               VARCHAR(64)   NOT NULL,
    [StoreIdMp]             VARCHAR(64)   NOT NULL,
    [CajaId]                INT           NOT NULL,
    [ExternalPosId]         VARCHAR(64)   NOT NULL,
    [NombrePosMp]           NVARCHAR(120) NOT NULL,
    [FixedAmount]           BIT           NOT NULL CONSTRAINT [DF_MpPos_Fixed] DEFAULT (0),
    [QrData]                NVARCHAR(500) NULL,
    [QrImageUrl]            NVARCHAR(500) NULL,
    [Activo]                BIT           NOT NULL CONSTRAINT [DF_MpPos_Activo] DEFAULT (1),
    [FechaCreacionUtc]      DATETIME2(0)  NOT NULL CONSTRAINT [DF_MpPos_Cre] DEFAULT (SYSUTCDATETIME()),
    [FechaActualizacionUtc] DATETIME2(0)  NOT NULL CONSTRAINT [DF_MpPos_Act] DEFAULT (SYSUTCDATETIME()),
    CONSTRAINT [PK_MpCajasPosMp] PRIMARY KEY CLUSTERED ([PosIdMp]),
    CONSTRAINT [FK_MpPos_Store] FOREIGN KEY ([StoreIdMp]) REFERENCES [mp].[SucursalesMp]([StoreIdMp]),
    CONSTRAINT [FK_MpPos_Caja] FOREIGN KEY ([CajaId]) REFERENCES [core].[Cajas]([CajaId]),
    CONSTRAINT [UQ_MpPos_StoreExternal] UNIQUE ([StoreIdMp], [ExternalPosId]),
    CONSTRAINT [UQ_MpPos_StoreCaja] UNIQUE ([StoreIdMp], [CajaId])
);
GO

-- 6.5 Terminales Point Smart Descubiertas y Asignadas a Caja (PK Natural: DeviceId)
CREATE TABLE [mp].[TerminalesPoint] (
    [DeviceId]              VARCHAR(100) NOT NULL,
    [MpUserId]              BIGINT       NOT NULL,
    [SucursalId]            INT          NOT NULL,
    [CajaId]                INT          NULL,
    [AliasTerminal]         NVARCHAR(80) NOT NULL,
    [ModoOperacion]         VARCHAR(15)  NOT NULL CONSTRAINT [DF_MpTerm_Modo] DEFAULT ('PDV'),
    [StoreIdMp]             VARCHAR(64)  NULL,
    [PosIdMp]               VARCHAR(64)  NULL,
    [ExternalId]            VARCHAR(64)  NULL,
    [NumeroSerie]           VARCHAR(80)  NULL,
    [ModeloDispositivo]     VARCHAR(60)  NULL,
    [EstadoOnboarding]      VARCHAR(25)  NOT NULL CONSTRAINT [DF_MpTerm_Onb] DEFAULT ('PENDIENTE_APP_MP'),
    [Activo]                BIT          NOT NULL CONSTRAINT [DF_MpTerm_Act] DEFAULT (1),
    [FechaVinculacionUtc]   DATETIME2(0) NOT NULL CONSTRAINT [DF_MpTerm_FecVinc] DEFAULT (SYSUTCDATETIME()),
    [UltimaVerificacionUtc] DATETIME2(0) NOT NULL CONSTRAINT [DF_MpTerm_Verif] DEFAULT (SYSUTCDATETIME()),
    CONSTRAINT [PK_MpTerminalesPoint] PRIMARY KEY CLUSTERED ([DeviceId]),
    CONSTRAINT [FK_MpTerm_Cuenta] FOREIGN KEY ([MpUserId]) REFERENCES [mp].[CuentasVinculadas]([MpUserId]),
    CONSTRAINT [FK_MpTerm_Sucursal] FOREIGN KEY ([SucursalId]) REFERENCES [core].[Sucursales]([SucursalId]),
    CONSTRAINT [FK_MpTerm_Caja] FOREIGN KEY ([CajaId]) REFERENCES [core].[Cajas]([CajaId]),
    CONSTRAINT [FK_MpTerm_PosMp] FOREIGN KEY ([PosIdMp]) REFERENCES [mp].[CajasPosMp]([PosIdMp]),
    CONSTRAINT [CK_MpTerm_Modo] CHECK ([ModoOperacion] IN ('PDV', 'SELF_SERVICE', 'STANDALONE')),
    CONSTRAINT [CK_MpTerm_EstadoOnboarding] CHECK ([EstadoOnboarding] IN ('PENDIENTE_APP_MP', 'VINCULADA_POS', 'MODO_INTEGRADO_ACTIVO', 'INACTIVA'))
);
GO

CREATE UNIQUE NONCLUSTERED INDEX [UX_MpTerminalesPoint_UnaActivaPorCaja]
    ON [mp].[TerminalesPoint] ([CajaId])
    WHERE [CajaId] IS NOT NULL AND [Activo] = 1;
GO

-- 6.6 Intenciones / Órdenes de Pago Point Smart (Orders API + Compatibilidad)
CREATE TABLE [mp].[IntencionesPago] (
    [IntencionPagoId]       UNIQUEIDENTIFIER NOT NULL CONSTRAINT [DF_MpInt_Id] DEFAULT (NEWSEQUENTIALID()),
    [DeviceId]              VARCHAR(100)     NOT NULL,
    [UsuarioId]             INT              NOT NULL,
    [OrigenTipo]            VARCHAR(15)      NOT NULL,
    [PagoVentaId]           BIGINT           NULL,
    [AbonoPedidoId]         BIGINT           NULL,
    [MpPaymentIntentId]     VARCHAR(80)      NULL,
    [MpOrderId]             VARCHAR(80)      NULL,
    [MpPaymentId]           BIGINT           NULL,
    [MpOrderPaymentId]      VARCHAR(80)      NULL,
    [ApiVersion]            VARCHAR(20)      NOT NULL CONSTRAINT [DF_MpInt_ApiVer] DEFAULT ('ORDERS_V1'),
    [Monto]                 DECIMAL(12,2)    NOT NULL,
    [Estado]                VARCHAR(20)      NOT NULL CONSTRAINT [DF_MpInt_Estado] DEFAULT ('CREADA'),
    [TipoTarjeta]           VARCHAR(20)      NULL,
    [Ultimos4Digitos]       CHAR(4)          NULL,
    [CodigoError]           VARCHAR(60)      NULL,
    [MensajeError]          NVARCHAR(400)    NULL,
    [FechaCreacionUtc]      DATETIME2(3)     NOT NULL CONSTRAINT [DF_MpInt_Cre] DEFAULT (SYSUTCDATETIME()),
    [FechaActualizacionUtc] DATETIME2(3)     NOT NULL CONSTRAINT [DF_MpInt_Act] DEFAULT (SYSUTCDATETIME()),
    CONSTRAINT [PK_MpIntencionesPago] PRIMARY KEY CLUSTERED ([IntencionPagoId]),
    CONSTRAINT [FK_MpInt_Terminal] FOREIGN KEY ([DeviceId]) REFERENCES [mp].[TerminalesPoint]([DeviceId]),
    CONSTRAINT [FK_MpInt_Usuario] FOREIGN KEY ([UsuarioId]) REFERENCES [core].[Usuarios]([UsuarioId]),
    CONSTRAINT [FK_MpInt_PagoVenta] FOREIGN KEY ([PagoVentaId]) REFERENCES [pos].[PagosVenta]([PagoVentaId]),
    CONSTRAINT [FK_MpInt_AbonoPedido] FOREIGN KEY ([AbonoPedidoId]) REFERENCES [pos].[AbonosPedidoCliente]([AbonoPedidoId]),
    CONSTRAINT [CK_MpInt_Monto] CHECK ([Monto] > 0.00),
    CONSTRAINT [CK_MpInt_Origen] CHECK ([OrigenTipo] IN ('VENTA', 'ABONO_PEDIDO')),
    CONSTRAINT [CK_MpInt_Estado] CHECK ([Estado] IN (
        'CREADA', 'OPEN', 'ON_TERMINAL', 'AT_TERMINAL', 'ACTION_REQUIRED',
        'PROCESSING', 'PROCESSED', 'FINISHED', 'CANCELED', 'ABANDONED',
        'EXPIRED', 'FAILED', 'REFUNDED', 'ERROR', 'TIMEOUT'
    )),
    CONSTRAINT [CK_MpInt_VinculoExclusivo] CHECK (
        ([OrigenTipo] = 'VENTA'        AND [AbonoPedidoId] IS NULL) OR
        ([OrigenTipo] = 'ABONO_PEDIDO' AND [PagoVentaId] IS NULL)
    ),
    CONSTRAINT [CK_MpInt_AprobadoConPaymentId] CHECK ([Estado] <> 'FINISHED' OR [MpPaymentId] IS NOT NULL OR [MpOrderPaymentId] IS NOT NULL),
    CONSTRAINT [CK_MpInt_Ultimos4] CHECK ([Ultimos4Digitos] IS NULL OR [Ultimos4Digitos] LIKE '[0-9][0-9][0-9][0-9]')
);
GO

CREATE UNIQUE NONCLUSTERED INDEX [UX_MpIntencionesPago_MpIntentId]
    ON [mp].[IntencionesPago] ([MpPaymentIntentId])
    WHERE [MpPaymentIntentId] IS NOT NULL;
GO

CREATE UNIQUE NONCLUSTERED INDEX [UX_MpIntencionesPago_MpOrderId]
    ON [mp].[IntencionesPago] ([MpOrderId])
    WHERE [MpOrderId] IS NOT NULL;
GO

-- 6.7 Auditoría inmutable de OAuth y Point (sin secretos)
CREATE TABLE [mp].[AuditoriaEventos] (
    [AuditoriaEventoId] BIGINT           IDENTITY(1,1) NOT NULL,
    [CorrelationId]     UNIQUEIDENTIFIER NOT NULL CONSTRAINT [DF_MpAud_Corr] DEFAULT (NEWSEQUENTIALID()),
    [NegocioId]         INT              NOT NULL,
    [SucursalId]        INT              NULL,
    [UsuarioId]         INT              NULL,
    [MpUserId]          BIGINT           NULL,
    [DeviceId]          VARCHAR(100)     NULL,
    [TipoEvento]        VARCHAR(40)      NOT NULL,
    [Resultado]         VARCHAR(15)      NOT NULL,
    [CodigoError]       VARCHAR(60)      NULL,
    [DetalleJson]       NVARCHAR(1000)   NULL,
    [EquipoOIp]         NVARCHAR(100)    NULL,
    [FechaEventoUtc]    DATETIME2(3)     NOT NULL CONSTRAINT [DF_MpAud_Fecha] DEFAULT (SYSUTCDATETIME()),
    CONSTRAINT [PK_MpAuditoriaEventos] PRIMARY KEY CLUSTERED ([AuditoriaEventoId]),
    CONSTRAINT [FK_MpAud_Negocio] FOREIGN KEY ([NegocioId]) REFERENCES [core].[Negocios]([NegocioId]),
    CONSTRAINT [FK_MpAud_Sucursal] FOREIGN KEY ([SucursalId]) REFERENCES [core].[Sucursales]([SucursalId]),
    CONSTRAINT [FK_MpAud_Usuario] FOREIGN KEY ([UsuarioId]) REFERENCES [core].[Usuarios]([UsuarioId]),
    CONSTRAINT [CK_MpAud_Resultado] CHECK ([Resultado] IN ('OK', 'ERROR', 'BLOQUEADO')),
    CONSTRAINT [CK_MpAud_TipoEvento] CHECK ([TipoEvento] IN (
        'OAUTH_INICIADO', 'OAUTH_CALLBACK_RECIBIDO', 'OAUTH_COMPLETADO', 'OAUTH_FALLIDO',
        'TOKEN_REFRESCADO', 'TOKEN_REFRESH_FALLIDO', 'CUENTA_REVOCADA',
        'STORE_CREADA', 'POS_CREADO', 'TERMINAL_DESCUBIERTA', 'TERMINAL_ASIGNADA',
        'MODO_OPERACION_CAMBIADO', 'ORDER_CREADA', 'ORDER_CONSULTADA', 'ORDER_CANCELADA'
    ))
);
GO

CREATE NONCLUSTERED INDEX [IX_MpAuditoriaEventos_NegocioFecha]
    ON [mp].[AuditoriaEventos] ([NegocioId], [FechaEventoUtc] DESC);
GO

/* ============================================================================
   7. TRIGGERS DE INTEGRIDAD MULTIFILA (Reglas que un CHECK no puede cubrir)
   ============================================================================ */

-- 7.1 Garantiza que el signo de MontoNeto coincida con NaturalezasMovimientoCaja.Signo
CREATE OR ALTER TRIGGER [pos].[TR_MovimientosCaja_ValidarSigno]
ON [pos].[MovimientosCaja]
AFTER INSERT, UPDATE
AS
BEGIN
    SET NOCOUNT ON;

    IF EXISTS (
        SELECT 1
        FROM inserted i
        INNER JOIN [pos].[NaturalezasMovimientoCaja] n
            ON n.[NaturalezaCodigo] = i.[NaturalezaCodigo]
        WHERE (n.[Signo] = 1  AND i.[MontoNeto] <= 0)
           OR (n.[Signo] = -1 AND i.[MontoNeto] >= 0)
    )
    BEGIN
        RAISERROR(N'El signo de MontoNeto no coincide con la naturaleza contable del movimiento.', 16, 1);
        ROLLBACK TRANSACTION;
        RETURN;
    END
END;
GO

-- 7.2 Impide sobrepagos y abonos a pedidos cancelados
CREATE OR ALTER TRIGGER [pos].[TR_AbonosPedidoCliente_ValidarLimite]
ON [pos].[AbonosPedidoCliente]
AFTER INSERT, UPDATE
AS
BEGIN
    SET NOCOUNT ON;

    IF EXISTS (
        SELECT 1
        FROM [pos].[PedidosClientes] p
        INNER JOIN (SELECT DISTINCT [PedidoClienteId] FROM inserted) aff
            ON aff.[PedidoClienteId] = p.[PedidoClienteId]
        WHERE p.[Estado] = 'CANCELADO'
    )
    BEGIN
        RAISERROR(N'No se pueden registrar abonos en un pedido con estado CANCELADO.', 16, 1);
        ROLLBACK TRANSACTION;
        RETURN;
    END

    IF EXISTS (
        SELECT 1
        FROM [pos].[PedidosClientes] p
        INNER JOIN (
            SELECT a.[PedidoClienteId], SUM(a.[MontoAbonado]) AS [TotalAbonado]
            FROM [pos].[AbonosPedidoCliente] a
            INNER JOIN (SELECT DISTINCT [PedidoClienteId] FROM inserted) aff
                ON aff.[PedidoClienteId] = a.[PedidoClienteId]
            GROUP BY a.[PedidoClienteId]
        ) s ON s.[PedidoClienteId] = p.[PedidoClienteId]
        WHERE s.[TotalAbonado] > p.[TotalPedido]
    )
    BEGIN
        RAISERROR(N'La suma total de abonos no puede exceder el TotalPedido del cliente.', 16, 1);
        ROLLBACK TRANSACTION;
        RETURN;
    END
END;
GO

/* ============================================================================
   8. VISTAS DE NEGOCIO (Cortes, Pedidos, Reportes Separados y Alertas Toast)
   ============================================================================ */

-- 8.1 Resumen en vivo de operaciones pendientes de corte por Caja
CREATE OR ALTER VIEW [pos].[vw_PendienteCorteCaja]
AS
SELECT
    c.[CajaId],
    c.[SucursalId],
    c.[NombreCaja],
    COALESCE(
        ult.[UltimaFechaCierreUtc],
        ISNULL(ven.[PrimeraVentaUtc], ISNULL(ab.[PrimerAbonoUtc], ISNULL(mov.[PrimerMovUtc], SYSUTCDATETIME())))
    ) AS [FechaInicioPeriodoUtc],
    CAST(ISNULL(pv.[VentasEfectivo], 0.00) + ISNULL(ab.[AbonosEfectivo], 0.00) AS DECIMAL(12,2))     AS [TotalVentasEfectivo],
    CAST(ISNULL(pv.[VentasTarjetaMp], 0.00) + ISNULL(ab.[AbonosTarjetaMp], 0.00) AS DECIMAL(12,2))   AS [TotalVentasTarjetaMp],
    CAST(ISNULL(pv.[VentasTransf], 0.00) + ISNULL(ab.[AbonosTransf], 0.00) AS DECIMAL(12,2))         AS [TotalVentasTransf],
    CAST(ISNULL(mov.[IngresosExtra], 0.00) AS DECIMAL(12,2))                                         AS [TotalIngresosExtra],
    CAST(ISNULL(mov.[GastosOperativos], 0.00) AS DECIMAL(12,2))                                      AS [TotalGastosOperativos],
    CAST(ISNULL(mov.[RetirosCaja], 0.00) AS DECIMAL(12,2))                                           AS [TotalRetirosCaja],
    CAST(ISNULL(mov.[DevolucionesEfectivo], 0.00) + ISNULL(mov.[ComprasCaja], 0.00) AS DECIMAL(12,2)) AS [TotalDevolucionesEf],
    CAST(ISNULL(mov.[ComprasCaja], 0.00) AS DECIMAL(12,2))                                           AS [TotalComprasCaja],
    CAST(
        CASE
            WHEN (ISNULL(pv.[VentasEfectivo], 0.00) + ISNULL(ab.[AbonosEfectivo], 0.00) + ISNULL(mov.[IngresosExtra], 0.00)
                - ISNULL(mov.[GastosOperativos], 0.00) - ISNULL(mov.[RetirosCaja], 0.00)
                - ISNULL(mov.[DevolucionesEfectivo], 0.00) - ISNULL(mov.[ComprasCaja], 0.00)) < 0.00
            THEN 0.00
            ELSE (ISNULL(pv.[VentasEfectivo], 0.00) + ISNULL(ab.[AbonosEfectivo], 0.00) + ISNULL(mov.[IngresosExtra], 0.00)
                - ISNULL(mov.[GastosOperativos], 0.00) - ISNULL(mov.[RetirosCaja], 0.00)
                - ISNULL(mov.[DevolucionesEfectivo], 0.00) - ISNULL(mov.[ComprasCaja], 0.00))
        END AS DECIMAL(12,2)
    ) AS [EfectivoEsperado],
    ISNULL(ap.[TotalAperturasCajon], 0) AS [TotalAperturasCajon],
    ISNULL(ap.[AperturasManuales], 0)   AS [AperturasManualesSinVenta],
    ISNULL(ven.[TotalVentas], 0) + ISNULL(ab.[TotalAbonos], 0) + ISNULL(mov.[TotalMovManuales], 0) AS [OperacionesPendientes]
FROM [core].[Cajas] c
LEFT JOIN (
    SELECT [CajaId], MAX([FechaCierreUtc]) AS [UltimaFechaCierreUtc]
    FROM [pos].[CortesCaja]
    GROUP BY [CajaId]
) ult ON ult.[CajaId] = c.[CajaId]
LEFT JOIN (
    SELECT [CajaId], COUNT(*) AS [TotalVentas], MIN([FechaHoraUtc]) AS [PrimeraVentaUtc]
    FROM [pos].[Ventas]
    WHERE [CorteCajaId] IS NULL AND [Estado] <> 'CANCELADA'
    GROUP BY [CajaId]
) ven ON ven.[CajaId] = c.[CajaId]
LEFT JOIN (
    SELECT
        v.[CajaId],
        SUM(CASE WHEN p.[MetodoPagoCodigo] = 'EFECTIVO'      THEN p.[MontoAplicado] ELSE 0.00 END) AS [VentasEfectivo],
        SUM(CASE WHEN p.[MetodoPagoCodigo] = 'TARJETA_MP'    THEN p.[MontoAplicado] ELSE 0.00 END) AS [VentasTarjetaMp],
        SUM(CASE WHEN p.[MetodoPagoCodigo] = 'TRANSFERENCIA' THEN p.[MontoAplicado] ELSE 0.00 END) AS [VentasTransf]
    FROM [pos].[Ventas] v
    INNER JOIN [pos].[PagosVenta] p ON p.[VentaId] = v.[VentaId]
    WHERE v.[CorteCajaId] IS NULL AND v.[Estado] <> 'CANCELADA'
    GROUP BY v.[CajaId]
) pv ON pv.[CajaId] = c.[CajaId]
LEFT JOIN (
    SELECT
        [CajaId],
        COUNT(*) AS [TotalAbonos],
        MIN([FechaAbonoUtc]) AS [PrimerAbonoUtc],
        SUM(CASE WHEN [MetodoPagoCodigo] = 'EFECTIVO'      THEN [MontoAbonado] ELSE 0.00 END) AS [AbonosEfectivo],
        SUM(CASE WHEN [MetodoPagoCodigo] = 'TARJETA_MP'    THEN [MontoAbonado] ELSE 0.00 END) AS [AbonosTarjetaMp],
        SUM(CASE WHEN [MetodoPagoCodigo] = 'TRANSFERENCIA' THEN [MontoAbonado] ELSE 0.00 END) AS [AbonosTransf]
    FROM [pos].[AbonosPedidoCliente]
    WHERE [CorteCajaId] IS NULL
    GROUP BY [CajaId]
) ab ON ab.[CajaId] = c.[CajaId]
LEFT JOIN (
    SELECT
        [CajaId],
        MIN([FechaHoraUtc]) AS [PrimerMovUtc],
        SUM(CASE WHEN [NaturalezaCodigo] = 'INGRESO_EXTRA'       THEN ABS([MontoNeto]) ELSE 0.00 END) AS [IngresosExtra],
        SUM(CASE WHEN [NaturalezaCodigo] = 'GASTO_OPERATIVO'     THEN ABS([MontoNeto]) ELSE 0.00 END) AS [GastosOperativos],
        SUM(CASE WHEN [NaturalezaCodigo] = 'RETIRO_CAJA'         THEN ABS([MontoNeto]) ELSE 0.00 END) AS [RetirosCaja],
        SUM(CASE WHEN [NaturalezaCodigo] = 'DEVOLUCION_EFECTIVO' THEN ABS([MontoNeto]) ELSE 0.00 END) AS [DevolucionesEfectivo],
        SUM(CASE WHEN [NaturalezaCodigo] = 'COMPRA_PROVEEDOR'    THEN ABS([MontoNeto]) ELSE 0.00 END) AS [ComprasCaja],
        SUM(CASE WHEN [NaturalezaCodigo] IN ('INGRESO_EXTRA', 'GASTO_OPERATIVO', 'RETIRO_CAJA') THEN 1 ELSE 0 END) AS [TotalMovManuales]
    FROM [pos].[MovimientosCaja]
    WHERE [CorteCajaId] IS NULL
    GROUP BY [CajaId]
) mov ON mov.[CajaId] = c.[CajaId]
LEFT JOIN (
    SELECT
        [CajaId],
        COUNT(*) AS [TotalAperturasCajon],
        SUM(CASE WHEN [MotivoApertura] = 'MANUAL_SIN_VENTA' THEN 1 ELSE 0 END) AS [AperturasManuales]
    FROM [pos].[AperturasCajon]
    WHERE [CorteCajaId] IS NULL
    GROUP BY [CajaId]
) ap ON ap.[CajaId] = c.[CajaId];
GO

-- 8.1b Resumen histórico de Cortes de Caja con auditoría de aperturas físicas
CREATE OR ALTER VIEW [pos].[vw_CortesCajaResumen]
AS
SELECT
    ct.[CorteCajaId],
    ct.[CajaId],
    c.[SucursalId],
    c.[NombreCaja],
    ct.[UsuarioCierreId],
    u.[NombreMostrar] AS [UsuarioCierreNombre],
    ct.[FechaInicioPeriodoUtc],
    ct.[FechaCierreUtc],
    ct.[TotalVentasEfectivo],
    ct.[TotalVentasTarjetaMp],
    ct.[TotalVentasTransf],
    ct.[TotalIngresosExtra],
    ct.[TotalGastosOperativos],
    ct.[TotalRetirosCaja],
    ct.[TotalDevolucionesEf],
    ct.[EfectivoEsperado],
    ct.[EfectivoContado],
    ct.[DiferenciaCierre],
    ct.[ObservacionesCierre],
    ISNULL(ap.[TotalAperturasCajon], 0) AS [TotalAperturasCajon],
    ISNULL(ap.[AperturasManuales], 0)   AS [AperturasManualesSinVenta]
FROM [pos].[CortesCaja] ct
INNER JOIN [core].[Cajas] c ON c.[CajaId] = ct.[CajaId]
INNER JOIN [core].[Usuarios] u ON u.[UsuarioId] = ct.[UsuarioCierreId]
LEFT JOIN (
    SELECT
        [CorteCajaId],
        COUNT(*) AS [TotalAperturasCajon],
        SUM(CASE WHEN [MotivoApertura] = 'MANUAL_SIN_VENTA' THEN 1 ELSE 0 END) AS [AperturasManuales]
    FROM [pos].[AperturasCajon]
    WHERE [CorteCajaId] IS NOT NULL
    GROUP BY [CorteCajaId]
) ap ON ap.[CorteCajaId] = ct.[CorteCajaId];
GO

-- 8.2 Resumen de Pedidos de Clientes (Calcula TotalAbonado y SaldoPendiente en 3FN)
CREATE OR ALTER VIEW [pos].[vw_PedidosClientesResumen]
AS
SELECT
    p.[PedidoClienteId],
    p.[SucursalId],
    p.[FolioPedido],
    c.[NombreCompleto]                               AS [ClienteNombre],
    c.[TelefonoContacto]                             AS [ClienteTelefono],
    p.[TotalPedido],
    ISNULL(a.[TotalAbonado], 0.00)                   AS [TotalAbonado],
    p.[TotalPedido] - ISNULL(a.[TotalAbonado], 0.00) AS [SaldoPendiente],
    p.[FechaCreacionUtc],
    p.[FechaEstimadaEntrega],
    p.[FechaEntregaRealUtc],
    p.[Estado]
FROM [pos].[PedidosClientes] p
INNER JOIN [pos].[Clientes] c ON c.[ClienteId] = p.[ClienteId]
LEFT JOIN (
    SELECT [PedidoClienteId], SUM([MontoAbonado]) AS [TotalAbonado]
    FROM [pos].[AbonosPedidoCliente]
    GROUP BY [PedidoClienteId]
) a ON a.[PedidoClienteId] = p.[PedidoClienteId];
GO

-- 8.3 Reporte de Ventas con desglose separado: Mostrador vs. Pedidos con Anticipo
CREATE OR ALTER VIEW [pos].[vw_ReporteVentasSeparado]
AS
SELECT
    'MOSTRADOR'                                   AS [ModalidadVenta],
    v.[SucursalId],
    CAST(v.[FechaHoraUtc] AS DATE)                AS [FechaUtc],
    v.[VentaId]                                   AS [DocumentoId],
    v.[FolioVenta]                                AS [Folio],
    v.[Estado],
    v.[TotalVenta]                                AS [IngresoVenta],
    ISNULL(d.[CostoTotal], 0.00)                  AS [CostoTotal],
    v.[TotalVenta] - ISNULL(d.[CostoTotal], 0.00) AS [GananciaBruta]
FROM [pos].[Ventas] v
LEFT JOIN (
    SELECT [VentaId], SUM([Cantidad] * [CostoUnitarioHistorico]) AS [CostoTotal]
    FROM [pos].[DetalleVentas]
    GROUP BY [VentaId]
) d ON d.[VentaId] = v.[VentaId]
WHERE v.[Estado] <> 'CANCELADA'

UNION ALL

SELECT
    'PEDIDO_ANTICIPO'                                 AS [ModalidadVenta],
    p.[SucursalId],
    CAST(p.[FechaCreacionUtc] AS DATE)                AS [FechaUtc],
    p.[PedidoClienteId]                               AS [DocumentoId],
    p.[FolioPedido]                                   AS [Folio],
    p.[Estado],
    ISNULL(ab.[TotalCobrado], 0.00)                   AS [IngresoVenta],
    ISNULL(dp.[CostoTotal], 0.00)                     AS [CostoTotal],
    CASE WHEN p.[Estado] = 'ENTREGADO'
         THEN p.[TotalPedido] - ISNULL(dp.[CostoTotal], 0.00)
         ELSE 0.00
    END                                               AS [GananciaBruta]
FROM [pos].[PedidosClientes] p
LEFT JOIN (
    SELECT [PedidoClienteId], SUM([MontoAbonado]) AS [TotalCobrado]
    FROM [pos].[AbonosPedidoCliente]
    GROUP BY [PedidoClienteId]
) ab ON ab.[PedidoClienteId] = p.[PedidoClienteId]
LEFT JOIN (
    SELECT [PedidoClienteId], SUM([Cantidad] * [CostoUnitarioHistorico]) AS [CostoTotal]
    FROM [pos].[DetallePedidosClientes]
    GROUP BY [PedidoClienteId]
) dp ON dp.[PedidoClienteId] = p.[PedidoClienteId]
WHERE p.[Estado] <> 'CANCELADO';
GO

-- 8.4 Gastos Recurrentes Próximos o Vencidos (Para Notificaciones Toast)
CREATE OR ALTER VIEW [pos].[vw_GastosRecurrentesPendientes]
AS
SELECT
    g.[GastoRecurrenteId],
    g.[SucursalId],
    c.[Nombre]                                                   AS [CategoriaNombre],
    g.[ConceptoBase],
    g.[MontoEstimado],
    g.[EsMontoVariable],
    g.[Frecuencia],
    g.[ProximaFechaPago],
    ult.[UltimaFechaPagoUtc],
    DATEDIFF(DAY, CAST(GETDATE() AS DATE), g.[ProximaFechaPago]) AS [DiasRestantes],
    CASE
        WHEN g.[ProximaFechaPago] < CAST(GETDATE() AS DATE) THEN 'VENCIDO'
        WHEN g.[ProximaFechaPago] = CAST(GETDATE() AS DATE) THEN 'HOY'
        ELSE 'PROXIMO'
    END                                                          AS [EstadoAlerta]
FROM [pos].[GastosRecurrentes] g
INNER JOIN [pos].[CategoriasMovimientoCaja] c
    ON c.[CategoriaMovimientoId] = g.[CategoriaMovimientoId]
LEFT JOIN (
    SELECT [GastoRecurrenteId], MAX([FechaHoraUtc]) AS [UltimaFechaPagoUtc]
    FROM [pos].[MovimientosCaja]
    WHERE [GastoRecurrenteId] IS NOT NULL
    GROUP BY [GastoRecurrenteId]
) ult ON ult.[GastoRecurrenteId] = g.[GastoRecurrenteId]
WHERE g.[Activo] = 1
  AND (g.[FechaFin] IS NULL OR g.[ProximaFechaPago] <= g.[FechaFin])
  AND g.[ProximaFechaPago] <= DATEADD(DAY, g.[DiasAnticipacionAlerta], CAST(GETDATE() AS DATE));
GO

-- 8.5 Alertas de Stock Bajo / Agotado (Para Notificaciones Toast; excluye servicios)
CREATE OR ALTER VIEW [inv].[vw_AlertasStockBajo]
AS
SELECT
    i.[SucursalId],
    p.[CodigoProducto],
    p.[Nombre] AS [ProductoNombre],
    d.[Nombre] AS [DepartamentoNombre],
    i.[StockActual],
    i.[StockReservado],
    i.[StockDisponible],
    i.[StockMinimo],
    CASE
        WHEN i.[StockDisponible] <= 0 THEN 'AGOTADO'
        ELSE 'STOCK_BAJO'
    END        AS [NivelAlerta]
FROM [inv].[InventarioSucursal] i
INNER JOIN [inv].[Productos] p     ON p.[CodigoProducto] = i.[CodigoProducto]
INNER JOIN [inv].[Departamentos] d ON d.[DepartamentoId] = p.[DepartamentoId]
WHERE p.[Activo] = 1
  AND p.[EsServicio] = 0
  AND p.[ControlaStock] = 1
  AND i.[StockDisponible] <= i.[StockMinimo];
GO

/* ============================================================================
   9. DATOS SEMILLA OBLIGATORIOS (Catálogos Fijos - Idempotentes)
   ============================================================================ */

MERGE [core].[Roles] AS target
USING (VALUES
    ('ADMIN',    N'Administrador', N'Control total, configuración, usuarios, reportes y acceso móvil'),
    ('VENDEDOR', N'Vendedor',      N'Operación de caja, cobros, pedidos de clientes y consultas básicas')
) AS source ([RolCodigo], [Nombre], [Descripcion])
ON target.[RolCodigo] = source.[RolCodigo]
WHEN NOT MATCHED THEN
    INSERT ([RolCodigo], [Nombre], [Descripcion])
    VALUES (source.[RolCodigo], source.[Nombre], source.[Descripcion]);
GO

MERGE [pos].[MetodosPago] AS target
USING (VALUES
    ('EFECTIVO',      N'Efectivo',                 0),
    ('TARJETA_MP',    N'Mercado Pago Point Smart', 1),
    ('TRANSFERENCIA', N'Transferencia SPEI',       0)
) AS source ([MetodoPagoCodigo], [Nombre], [RequiereTerminal])
ON target.[MetodoPagoCodigo] = source.[MetodoPagoCodigo]
WHEN NOT MATCHED THEN
    INSERT ([MetodoPagoCodigo], [Nombre], [RequiereTerminal])
    VALUES (source.[MetodoPagoCodigo], source.[Nombre], source.[RequiereTerminal]);
GO

MERGE [pos].[NaturalezasMovimientoCaja] AS target
USING (VALUES
    -- Automáticos del sistema
    ('VENTA_EFECTIVO',      N'Venta en mostrador (efectivo)',     1, 1, 0, 1),
    ('ANTICIPO_PEDIDO',     N'Anticipo de pedido en efectivo',    1, 1, 0, 1),
    ('LIQUIDACION_PEDIDO',  N'Liquidación de pedido en efectivo', 1, 1, 0, 1),
    ('DEVOLUCION_EFECTIVO', N'Devolución a cliente en efectivo', -1, 1, 0, 1),
    ('COMPRA_PROVEEDOR',    N'Pago de compra a proveedor',       -1, 1, 0, 1),
    -- Manuales con categorías personalizables
    ('GASTO_OPERATIVO',     N'Gasto operativo',                  -1, 0, 1, 1),
    ('RETIRO_CAJA',         N'Retiro / corte parcial de caja',   -1, 0, 1, 0),
    ('INGRESO_EXTRA',       N'Ingreso extraordinario',            1, 0, 1, 0)
) AS source (
    [NaturalezaCodigo], [Nombre], [Signo], [EsAutomatico], [PermiteCategoriasUsuario], [AfectaUtilidadOperativa]
)
ON target.[NaturalezaCodigo] = source.[NaturalezaCodigo]
WHEN NOT MATCHED THEN
    INSERT ([NaturalezaCodigo], [Nombre], [Signo], [EsAutomatico], [PermiteCategoriasUsuario], [AfectaUtilidadOperativa])
    VALUES (source.[NaturalezaCodigo], source.[Nombre], source.[Signo], source.[EsAutomatico], source.[PermiteCategoriasUsuario], source.[AfectaUtilidadOperativa]);
GO
