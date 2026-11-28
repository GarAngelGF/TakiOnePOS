/* ============================================================================
   MIGRACIÓN INCREMENTAL IDEMPOTENTE: 20261128_02_cortes_caja_y_pos_touch.sql
   BASE DE DATOS: TakiOneBD (SQL Server | EF Core Database-First | 3FN)
   OBJETIVO:
     1. Reemplazar pos.SesionesCaja por pos.CortesCaja (solo cierre/corte, sin turnos obligatorios)
     2. Reemplazar SesionCajaId por CajaId + CorteCajaId (NULL = pendiente de corte)
     3. Eliminar 'APERTURA' de NaturalezasMovimientoCaja y 'APERTURA_TURNO' de AperturasCajon
     4. Crear vistas pos.vw_PendienteCorteCaja y pos.vw_CortesCajaResumen (y quitar vw_SesionesCajaResumen)
     5. Agregar configuración de teclado virtual y cuadrícula táctil en core.Cajas
     6. Agregar campos visuales táctiles en inv.Departamentos, inv.Productos y pos.CategoriasMovimientoCaja
     7. Crear tabla pos.AccesosRapidosPos en 3FN
   ============================================================================ */

USE [TakiOneBD];
GO

SET ANSI_NULLS ON;
SET QUOTED_IDENTIFIER ON;
SET XACT_ABORT ON;
GO

BEGIN TRANSACTION;

-- ============================================================================
-- 1. Configuración de Teclado Virtual y Layout por Estación (core.Cajas)
-- ============================================================================
IF COL_LENGTH(N'core.Cajas', N'TecladoVirtualModo') IS NULL
    ALTER TABLE [core].[Cajas]
        ADD [TecladoVirtualModo] VARCHAR(20) NOT NULL
            CONSTRAINT [DF_Cajas_TecladoModo] DEFAULT ('COMPLETO');

IF COL_LENGTH(N'core.Cajas', N'MostrarPadNumericoPos') IS NULL
    ALTER TABLE [core].[Cajas]
        ADD [MostrarPadNumericoPos] BIT NOT NULL
            CONSTRAINT [DF_Cajas_MostrarNumPad] DEFAULT (1);

IF COL_LENGTH(N'core.Cajas', N'MostrarCuadriculaRapidaPos') IS NULL
    ALTER TABLE [core].[Cajas]
        ADD [MostrarCuadriculaRapidaPos] BIT NOT NULL
            CONSTRAINT [DF_Cajas_MostrarGrid] DEFAULT (1);

IF COL_LENGTH(N'core.Cajas', N'ColumnasCuadriculaPos') IS NULL
    ALTER TABLE [core].[Cajas]
        ADD [ColumnasCuadriculaPos] TINYINT NOT NULL
            CONSTRAINT [DF_Cajas_ColsGrid] DEFAULT (4);

IF NOT EXISTS (SELECT 1 FROM sys.check_constraints WHERE name = N'CK_Cajas_TecladoVirtualModo')
    EXEC(N'ALTER TABLE [core].[Cajas] ADD CONSTRAINT [CK_Cajas_TecladoVirtualModo] CHECK ([TecladoVirtualModo] IN (''COMPLETO'', ''SOLO_NUMERICO'', ''DESACTIVADO''));');

IF NOT EXISTS (SELECT 1 FROM sys.check_constraints WHERE name = N'CK_Cajas_ColumnasCuadricula')
    EXEC(N'ALTER TABLE [core].[Cajas] ADD CONSTRAINT [CK_Cajas_ColumnasCuadricula] CHECK ([ColumnasCuadriculaPos] BETWEEN 3 AND 10);');

-- ============================================================================
-- 2. Catálogo Visual Táctil (inv.Departamentos, inv.Productos, pos.CategoriasMovimientoCaja)
-- ============================================================================
IF COL_LENGTH(N'inv.Departamentos', N'ImagenRuta') IS NULL
    ALTER TABLE [inv].[Departamentos] ADD [ImagenRuta] NVARCHAR(300) NULL;

IF COL_LENGTH(N'inv.Departamentos', N'ColorTarjetaHex') IS NULL
    ALTER TABLE [inv].[Departamentos]
        ADD [ColorTarjetaHex] CHAR(7) NOT NULL
            CONSTRAINT [DF_Departamentos_Color] DEFAULT ('#EFF6FF');

IF COL_LENGTH(N'inv.Departamentos', N'OrdenVisual') IS NULL
    ALTER TABLE [inv].[Departamentos]
        ADD [OrdenVisual] INT NOT NULL
            CONSTRAINT [DF_Departamentos_Orden] DEFAULT (0);

IF NOT EXISTS (SELECT 1 FROM sys.check_constraints WHERE name = N'CK_Departamentos_ColorHex')
    EXEC(N'ALTER TABLE [inv].[Departamentos] ADD CONSTRAINT [CK_Departamentos_ColorHex] CHECK ([ColorTarjetaHex] LIKE ''#[0-9A-Fa-f][0-9A-Fa-f][0-9A-Fa-f][0-9A-Fa-f][0-9A-Fa-f][0-9A-Fa-f]'');');

IF COL_LENGTH(N'inv.Productos', N'ImagenRuta') IS NULL
    ALTER TABLE [inv].[Productos] ADD [ImagenRuta] NVARCHAR(300) NULL;

IF COL_LENGTH(N'inv.Productos', N'ColorTarjetaHex') IS NULL
    ALTER TABLE [inv].[Productos]
        ADD [ColorTarjetaHex] CHAR(7) NOT NULL
            CONSTRAINT [DF_Productos_Color] DEFAULT ('#F8FAFC');

IF COL_LENGTH(N'inv.Productos', N'PermiteVentaPorMonto') IS NULL
    ALTER TABLE [inv].[Productos]
        ADD [PermiteVentaPorMonto] BIT NOT NULL
            CONSTRAINT [DF_Productos_VentaMonto] DEFAULT (0);

IF NOT EXISTS (SELECT 1 FROM sys.check_constraints WHERE name = N'CK_Productos_ColorHex')
    EXEC(N'ALTER TABLE [inv].[Productos] ADD CONSTRAINT [CK_Productos_ColorHex] CHECK ([ColorTarjetaHex] LIKE ''#[0-9A-Fa-f][0-9A-Fa-f][0-9A-Fa-f][0-9A-Fa-f][0-9A-Fa-f][0-9A-Fa-f]'');');

IF COL_LENGTH(N'pos.CategoriasMovimientoCaja', N'RequiereConcepto') IS NULL
    ALTER TABLE [pos].[CategoriasMovimientoCaja]
        ADD [RequiereConcepto] BIT NOT NULL
            CONSTRAINT [DF_CatMovCaja_ReqConcepto] DEFAULT (0);

-- ============================================================================
-- 3. Cuadrícula de Accesos Rápidos del POS (pos.AccesosRapidosPos)
-- ============================================================================
IF OBJECT_ID(N'pos.AccesosRapidosPos', N'U') IS NULL
BEGIN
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

    CREATE NONCLUSTERED INDEX [IX_AccesosRapidosPos_SucursalOrden]
        ON [pos].[AccesosRapidosPos] ([SucursalId], [PosicionOrden])
        WHERE [Activo] = 1;
END;

-- ============================================================================
-- 4. Crear [pos].[CortesCaja] (sustituye a [pos].[SesionesCaja])
-- ============================================================================
IF OBJECT_ID(N'pos.CortesCaja', N'U') IS NULL
BEGIN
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

    CREATE NONCLUSTERED INDEX [IX_CortesCaja_CajaFecha]
        ON [pos].[CortesCaja] ([CajaId], [FechaCierreUtc] DESC);
END;

-- ============================================================================
-- 5. Migrar tablas operativas: SesionCajaId -> CajaId + CorteCajaId
-- ============================================================================

-- 5.1 pos.AperturasCajon
IF COL_LENGTH(N'pos.AperturasCajon', N'CajaId') IS NULL
    ALTER TABLE [pos].[AperturasCajon] ADD [CajaId] INT NULL;
IF COL_LENGTH(N'pos.AperturasCajon', N'CorteCajaId') IS NULL
    ALTER TABLE [pos].[AperturasCajon] ADD [CorteCajaId] BIGINT NULL;

IF OBJECT_ID(N'pos.SesionesCaja', N'U') IS NOT NULL AND COL_LENGTH(N'pos.AperturasCajon', N'SesionCajaId') IS NOT NULL
    EXEC(N'UPDATE a SET a.[CajaId] = s.[CajaId] FROM [pos].[AperturasCajon] a INNER JOIN [pos].[SesionesCaja] s ON s.[SesionCajaId] = a.[SesionCajaId] WHERE a.[CajaId] IS NULL;');

IF EXISTS (SELECT 1 FROM sys.foreign_keys WHERE name = N'FK_ApCajon_Sesion')
    ALTER TABLE [pos].[AperturasCajon] DROP CONSTRAINT [FK_ApCajon_Sesion];
IF EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_AperturasCajon_SesionFecha' AND object_id = OBJECT_ID(N'pos.AperturasCajon'))
    DROP INDEX [IX_AperturasCajon_SesionFecha] ON [pos].[AperturasCajon];
IF COL_LENGTH(N'pos.AperturasCajon', N'SesionCajaId') IS NOT NULL
    ALTER TABLE [pos].[AperturasCajon] DROP COLUMN [SesionCajaId];

EXEC(N'DELETE FROM [pos].[AperturasCajon] WHERE [MotivoApertura] = ''APERTURA_TURNO'';');
IF EXISTS (SELECT 1 FROM sys.check_constraints WHERE name = N'CK_ApCajon_Motivo')
    ALTER TABLE [pos].[AperturasCajon] DROP CONSTRAINT [CK_ApCajon_Motivo];
EXEC(N'ALTER TABLE [pos].[AperturasCajon] ALTER COLUMN [CajaId] INT NOT NULL;');
EXEC(N'ALTER TABLE [pos].[AperturasCajon] ADD CONSTRAINT [CK_ApCajon_Motivo] CHECK ([MotivoApertura] IN (''VENTA_EFECTIVO'', ''ANTICIPO_PEDIDO'', ''LIQUIDACION_PEDIDO'', ''GASTO_OPERATIVO'', ''RETIRO_CAJA'', ''INGRESO_EXTRA'', ''DEVOLUCION'', ''COMPRA_PROVEEDOR'', ''CORTE_CAJA'', ''MANUAL_SIN_VENTA''));');
IF NOT EXISTS (SELECT 1 FROM sys.foreign_keys WHERE name = N'FK_ApCajon_Caja')
    EXEC(N'ALTER TABLE [pos].[AperturasCajon] ADD CONSTRAINT [FK_ApCajon_Caja] FOREIGN KEY ([CajaId]) REFERENCES [core].[Cajas]([CajaId]);');
IF NOT EXISTS (SELECT 1 FROM sys.foreign_keys WHERE name = N'FK_ApCajon_Corte')
    EXEC(N'ALTER TABLE [pos].[AperturasCajon] ADD CONSTRAINT [FK_ApCajon_Corte] FOREIGN KEY ([CorteCajaId]) REFERENCES [pos].[CortesCaja]([CorteCajaId]);');
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_AperturasCajon_CajaCorteFecha' AND object_id = OBJECT_ID(N'pos.AperturasCajon'))
    EXEC(N'CREATE NONCLUSTERED INDEX [IX_AperturasCajon_CajaCorteFecha] ON [pos].[AperturasCajon] ([CajaId], [CorteCajaId], [FechaHoraUtc]);');

-- 5.2 pos.MovimientosCaja
IF COL_LENGTH(N'pos.MovimientosCaja', N'CajaId') IS NULL
    ALTER TABLE [pos].[MovimientosCaja] ADD [CajaId] INT NULL;
IF COL_LENGTH(N'pos.MovimientosCaja', N'CorteCajaId') IS NULL
    ALTER TABLE [pos].[MovimientosCaja] ADD [CorteCajaId] BIGINT NULL;

IF OBJECT_ID(N'pos.SesionesCaja', N'U') IS NOT NULL AND COL_LENGTH(N'pos.MovimientosCaja', N'SesionCajaId') IS NOT NULL
    EXEC(N'UPDATE m SET m.[CajaId] = s.[CajaId] FROM [pos].[MovimientosCaja] m INNER JOIN [pos].[SesionesCaja] s ON s.[SesionCajaId] = m.[SesionCajaId] WHERE m.[CajaId] IS NULL;');

EXEC(N'DELETE FROM [pos].[MovimientosCaja] WHERE [NaturalezaCodigo] = ''APERTURA'';');
IF EXISTS (SELECT 1 FROM sys.foreign_keys WHERE name = N'FK_MovCaja_Sesion')
    ALTER TABLE [pos].[MovimientosCaja] DROP CONSTRAINT [FK_MovCaja_Sesion];
IF EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_MovimientosCaja_SesionFecha' AND object_id = OBJECT_ID(N'pos.MovimientosCaja'))
    DROP INDEX [IX_MovimientosCaja_SesionFecha] ON [pos].[MovimientosCaja];
IF COL_LENGTH(N'pos.MovimientosCaja', N'SesionCajaId') IS NOT NULL
    ALTER TABLE [pos].[MovimientosCaja] DROP COLUMN [SesionCajaId];

EXEC(N'ALTER TABLE [pos].[MovimientosCaja] ALTER COLUMN [CajaId] INT NOT NULL;');
IF NOT EXISTS (SELECT 1 FROM sys.foreign_keys WHERE name = N'FK_MovCaja_Caja')
    EXEC(N'ALTER TABLE [pos].[MovimientosCaja] ADD CONSTRAINT [FK_MovCaja_Caja] FOREIGN KEY ([CajaId]) REFERENCES [core].[Cajas]([CajaId]);');
IF NOT EXISTS (SELECT 1 FROM sys.foreign_keys WHERE name = N'FK_MovCaja_Corte')
    EXEC(N'ALTER TABLE [pos].[MovimientosCaja] ADD CONSTRAINT [FK_MovCaja_Corte] FOREIGN KEY ([CorteCajaId]) REFERENCES [pos].[CortesCaja]([CorteCajaId]);');
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_MovimientosCaja_CajaCorteFecha' AND object_id = OBJECT_ID(N'pos.MovimientosCaja'))
    EXEC(N'CREATE NONCLUSTERED INDEX [IX_MovimientosCaja_CajaCorteFecha] ON [pos].[MovimientosCaja] ([CajaId], [CorteCajaId], [FechaHoraUtc]);');

-- 5.3 pos.Ventas
IF COL_LENGTH(N'pos.Ventas', N'CajaId') IS NULL
    ALTER TABLE [pos].[Ventas] ADD [CajaId] INT NULL;
IF COL_LENGTH(N'pos.Ventas', N'CorteCajaId') IS NULL
    ALTER TABLE [pos].[Ventas] ADD [CorteCajaId] BIGINT NULL;

IF OBJECT_ID(N'pos.SesionesCaja', N'U') IS NOT NULL AND COL_LENGTH(N'pos.Ventas', N'SesionCajaId') IS NOT NULL
    EXEC(N'UPDATE v SET v.[CajaId] = s.[CajaId] FROM [pos].[Ventas] v INNER JOIN [pos].[SesionesCaja] s ON s.[SesionCajaId] = v.[SesionCajaId] WHERE v.[CajaId] IS NULL;');

IF EXISTS (SELECT 1 FROM sys.foreign_keys WHERE name = N'FK_Ventas_SesionCaja')
    ALTER TABLE [pos].[Ventas] DROP CONSTRAINT [FK_Ventas_SesionCaja];
IF COL_LENGTH(N'pos.Ventas', N'SesionCajaId') IS NOT NULL
    ALTER TABLE [pos].[Ventas] DROP COLUMN [SesionCajaId];

EXEC(N'ALTER TABLE [pos].[Ventas] ALTER COLUMN [CajaId] INT NOT NULL;');
IF NOT EXISTS (SELECT 1 FROM sys.foreign_keys WHERE name = N'FK_Ventas_Cajas')
    EXEC(N'ALTER TABLE [pos].[Ventas] ADD CONSTRAINT [FK_Ventas_Cajas] FOREIGN KEY ([CajaId]) REFERENCES [core].[Cajas]([CajaId]);');
IF NOT EXISTS (SELECT 1 FROM sys.foreign_keys WHERE name = N'FK_Ventas_CorteCaja')
    EXEC(N'ALTER TABLE [pos].[Ventas] ADD CONSTRAINT [FK_Ventas_CorteCaja] FOREIGN KEY ([CorteCajaId]) REFERENCES [pos].[CortesCaja]([CorteCajaId]);');
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_Ventas_CajaCorte' AND object_id = OBJECT_ID(N'pos.Ventas'))
    EXEC(N'CREATE NONCLUSTERED INDEX [IX_Ventas_CajaCorte] ON [pos].[Ventas] ([CajaId], [CorteCajaId], [FechaHoraUtc]);');

-- 5.4 pos.AbonosPedidoCliente
IF COL_LENGTH(N'pos.AbonosPedidoCliente', N'CajaId') IS NULL
    ALTER TABLE [pos].[AbonosPedidoCliente] ADD [CajaId] INT NULL;
IF COL_LENGTH(N'pos.AbonosPedidoCliente', N'CorteCajaId') IS NULL
    ALTER TABLE [pos].[AbonosPedidoCliente] ADD [CorteCajaId] BIGINT NULL;

IF OBJECT_ID(N'pos.SesionesCaja', N'U') IS NOT NULL AND COL_LENGTH(N'pos.AbonosPedidoCliente', N'SesionCajaId') IS NOT NULL
    EXEC(N'UPDATE a SET a.[CajaId] = s.[CajaId] FROM [pos].[AbonosPedidoCliente] a INNER JOIN [pos].[SesionesCaja] s ON s.[SesionCajaId] = a.[SesionCajaId] WHERE a.[CajaId] IS NULL;');

IF EXISTS (SELECT 1 FROM sys.foreign_keys WHERE name = N'FK_Abono_Sesion')
    ALTER TABLE [pos].[AbonosPedidoCliente] DROP CONSTRAINT [FK_Abono_Sesion];
IF COL_LENGTH(N'pos.AbonosPedidoCliente', N'SesionCajaId') IS NOT NULL
    ALTER TABLE [pos].[AbonosPedidoCliente] DROP COLUMN [SesionCajaId];

EXEC(N'ALTER TABLE [pos].[AbonosPedidoCliente] ALTER COLUMN [CajaId] INT NOT NULL;');
IF NOT EXISTS (SELECT 1 FROM sys.foreign_keys WHERE name = N'FK_Abono_Caja')
    EXEC(N'ALTER TABLE [pos].[AbonosPedidoCliente] ADD CONSTRAINT [FK_Abono_Caja] FOREIGN KEY ([CajaId]) REFERENCES [core].[Cajas]([CajaId]);');
IF NOT EXISTS (SELECT 1 FROM sys.foreign_keys WHERE name = N'FK_Abono_Corte')
    EXEC(N'ALTER TABLE [pos].[AbonosPedidoCliente] ADD CONSTRAINT [FK_Abono_Corte] FOREIGN KEY ([CorteCajaId]) REFERENCES [pos].[CortesCaja]([CorteCajaId]);');

-- 5.5 pos.Compras
IF COL_LENGTH(N'pos.Compras', N'CajaId') IS NULL
    ALTER TABLE [pos].[Compras] ADD [CajaId] INT NULL;
IF COL_LENGTH(N'pos.Compras', N'CorteCajaId') IS NULL
    ALTER TABLE [pos].[Compras] ADD [CorteCajaId] BIGINT NULL;

IF OBJECT_ID(N'pos.SesionesCaja', N'U') IS NOT NULL AND COL_LENGTH(N'pos.Compras', N'SesionCajaId') IS NOT NULL
    EXEC(N'UPDATE c SET c.[CajaId] = s.[CajaId] FROM [pos].[Compras] c INNER JOIN [pos].[SesionesCaja] s ON s.[SesionCajaId] = c.[SesionCajaId] WHERE c.[CajaId] IS NULL;');

IF EXISTS (SELECT 1 FROM sys.check_constraints WHERE name = N'CK_Compras_PagoCaja')
    ALTER TABLE [pos].[Compras] DROP CONSTRAINT [CK_Compras_PagoCaja];
IF EXISTS (SELECT 1 FROM sys.foreign_keys WHERE name = N'FK_Compras_SesionCaja')
    ALTER TABLE [pos].[Compras] DROP CONSTRAINT [FK_Compras_SesionCaja];
IF COL_LENGTH(N'pos.Compras', N'SesionCajaId') IS NOT NULL
    ALTER TABLE [pos].[Compras] DROP COLUMN [SesionCajaId];

EXEC(N'ALTER TABLE [pos].[Compras] ADD CONSTRAINT [CK_Compras_PagoCaja] CHECK ([PagadaDesdeCaja] = 0 OR [CajaId] IS NOT NULL);');
IF NOT EXISTS (SELECT 1 FROM sys.foreign_keys WHERE name = N'FK_Compras_Cajas')
    EXEC(N'ALTER TABLE [pos].[Compras] ADD CONSTRAINT [FK_Compras_Cajas] FOREIGN KEY ([CajaId]) REFERENCES [core].[Cajas]([CajaId]);');
IF NOT EXISTS (SELECT 1 FROM sys.foreign_keys WHERE name = N'FK_Compras_CorteCaja')
    EXEC(N'ALTER TABLE [pos].[Compras] ADD CONSTRAINT [FK_Compras_CorteCaja] FOREIGN KEY ([CorteCajaId]) REFERENCES [pos].[CortesCaja]([CorteCajaId]);');

-- 5.6 pos.Devoluciones
IF COL_LENGTH(N'pos.Devoluciones', N'CajaId') IS NULL
    ALTER TABLE [pos].[Devoluciones] ADD [CajaId] INT NULL;
IF COL_LENGTH(N'pos.Devoluciones', N'CorteCajaId') IS NULL
    ALTER TABLE [pos].[Devoluciones] ADD [CorteCajaId] BIGINT NULL;

IF OBJECT_ID(N'pos.SesionesCaja', N'U') IS NOT NULL AND COL_LENGTH(N'pos.Devoluciones', N'SesionCajaId') IS NOT NULL
    EXEC(N'UPDATE d SET d.[CajaId] = s.[CajaId] FROM [pos].[Devoluciones] d INNER JOIN [pos].[SesionesCaja] s ON s.[SesionCajaId] = d.[SesionCajaId] WHERE d.[CajaId] IS NULL;');

IF EXISTS (SELECT 1 FROM sys.check_constraints WHERE name = N'CK_Dev_CajaRequerida')
    ALTER TABLE [pos].[Devoluciones] DROP CONSTRAINT [CK_Dev_CajaRequerida];
IF EXISTS (SELECT 1 FROM sys.foreign_keys WHERE name = N'FK_Dev_Sesion')
    ALTER TABLE [pos].[Devoluciones] DROP CONSTRAINT [FK_Dev_Sesion];
IF COL_LENGTH(N'pos.Devoluciones', N'SesionCajaId') IS NOT NULL
    ALTER TABLE [pos].[Devoluciones] DROP COLUMN [SesionCajaId];

EXEC(N'ALTER TABLE [pos].[Devoluciones] ADD CONSTRAINT [CK_Dev_CajaRequerida] CHECK ([AfectaCajaEfectivo] = 0 OR [CajaId] IS NOT NULL);');
IF NOT EXISTS (SELECT 1 FROM sys.foreign_keys WHERE name = N'FK_Dev_Caja')
    EXEC(N'ALTER TABLE [pos].[Devoluciones] ADD CONSTRAINT [FK_Dev_Caja] FOREIGN KEY ([CajaId]) REFERENCES [core].[Cajas]([CajaId]);');
IF NOT EXISTS (SELECT 1 FROM sys.foreign_keys WHERE name = N'FK_Dev_Corte')
    EXEC(N'ALTER TABLE [pos].[Devoluciones] ADD CONSTRAINT [FK_Dev_Corte] FOREIGN KEY ([CorteCajaId]) REFERENCES [pos].[CortesCaja]([CorteCajaId]);');

-- ============================================================================
-- 6. Eliminar vw_SesionesCajaResumen, pos.SesionesCaja y naturaleza APERTURA
-- ============================================================================
IF OBJECT_ID(N'pos.vw_SesionesCajaResumen', N'V') IS NOT NULL
    DROP VIEW [pos].[vw_SesionesCajaResumen];

IF OBJECT_ID(N'pos.SesionesCaja', N'U') IS NOT NULL
    DROP TABLE [pos].[SesionesCaja];

DELETE FROM [pos].[NaturalezasMovimientoCaja]
WHERE [NaturalezaCodigo] = 'APERTURA';

COMMIT TRANSACTION;
GO

-- ============================================================================
-- 7. Vistas de Cierre / Corte Instantáneo: vw_PendienteCorteCaja y vw_CortesCajaResumen
-- ============================================================================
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
