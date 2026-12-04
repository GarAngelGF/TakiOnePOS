/* ============================================================================
   MIGRACIÓN INCREMENTAL IDEMPOTENTE: 20261204_04_cambio_corte_auto_cajon_pedidos_ticket.sql
   BASE DE DATOS: TakiOneBD (SQL Server)
   CAMBIOS:
     1. [core].[Negocios]:
        - [PermitirAperturaCajonSinVenta] BIT NOT NULL DEFAULT (1)
        - [TicketEncabezadoTexto] NVARCHAR(300) NULL
        - [TicketPieTexto] NVARCHAR(300) NULL
        - [LogoImagenRuta] NVARCHAR(300) NULL
        - [IncluirLogoEnTicket] BIT NOT NULL DEFAULT (0)
     2. [pos].[CortesCaja] + [pos].[vw_CortesCajaResumen]:
        - [EsCorteAutomatico] BIT NOT NULL DEFAULT (0)
        - [ConteoPendiente] BIT NOT NULL DEFAULT (0)
        - [UsuarioConteoId] INT NULL (FK -> core.Usuarios)
        - [FechaConteoRealUtc] DATETIME2(0) NULL
     3. [pos].[PedidosClientes] + [pos].[vw_PedidosClientesResumen]:
        - [FechaEstimadaEntrega] DATE NULL
        - [DescontarInventario] BIT NOT NULL DEFAULT (1)
        - Ajuste de índice [IX_PedidosClientes_SucursalEstadoFecha] a ([SucursalId], [Estado], [FechaCreacionUtc] DESC)
   ============================================================================ */

USE [TakiOneBD];
GO

SET ANSI_NULLS ON;
SET QUOTED_IDENTIFIER ON;
SET XACT_ABORT ON;
GO

BEGIN TRANSACTION;

-- ============================================================================
-- 1. POLÍTICAS DE CAJÓN Y PERSONALIZACIÓN DE TICKET/LOGO EN [core].[Negocios]
-- ============================================================================
IF COL_LENGTH(N'core.Negocios', N'PermitirAperturaCajonSinVenta') IS NULL
BEGIN
    ALTER TABLE [core].[Negocios]
        ADD [PermitirAperturaCajonSinVenta] BIT NOT NULL
            CONSTRAINT [DF_Negocios_PermitirApManual] DEFAULT (1);
END;

IF COL_LENGTH(N'core.Negocios', N'TicketEncabezadoTexto') IS NULL
BEGIN
    ALTER TABLE [core].[Negocios]
        ADD [TicketEncabezadoTexto] NVARCHAR(300) NULL;
END;

IF COL_LENGTH(N'core.Negocios', N'TicketPieTexto') IS NULL
BEGIN
    ALTER TABLE [core].[Negocios]
        ADD [TicketPieTexto] NVARCHAR(300) NULL;
END;

IF COL_LENGTH(N'core.Negocios', N'LogoImagenRuta') IS NULL
BEGIN
    ALTER TABLE [core].[Negocios]
        ADD [LogoImagenRuta] NVARCHAR(300) NULL;
END;

IF COL_LENGTH(N'core.Negocios', N'IncluirLogoEnTicket') IS NULL
BEGIN
    ALTER TABLE [core].[Negocios]
        ADD [IncluirLogoEnTicket] BIT NOT NULL
            CONSTRAINT [DF_Negocios_IncluirLogo] DEFAULT (0);
END;

-- ============================================================================
-- 2. CORTE AUTOMÁTICO POR CAMBIO DE DÍA Y CONTEO DIFERIDO EN [pos].[CortesCaja]
-- ============================================================================
IF COL_LENGTH(N'pos.CortesCaja', N'EsCorteAutomatico') IS NULL
BEGIN
    ALTER TABLE [pos].[CortesCaja]
        ADD [EsCorteAutomatico] BIT NOT NULL
            CONSTRAINT [DF_CortesCaja_EsAuto] DEFAULT (0);
END;

IF COL_LENGTH(N'pos.CortesCaja', N'ConteoPendiente') IS NULL
BEGIN
    ALTER TABLE [pos].[CortesCaja]
        ADD [ConteoPendiente] BIT NOT NULL
            CONSTRAINT [DF_CortesCaja_ConteoPend] DEFAULT (0);
END;

IF COL_LENGTH(N'pos.CortesCaja', N'UsuarioConteoId') IS NULL
BEGIN
    ALTER TABLE [pos].[CortesCaja]
        ADD [UsuarioConteoId] INT NULL;
END;

IF COL_LENGTH(N'pos.CortesCaja', N'FechaConteoRealUtc') IS NULL
BEGIN
    ALTER TABLE [pos].[CortesCaja]
        ADD [FechaConteoRealUtc] DATETIME2(0) NULL;
END;

IF NOT EXISTS (SELECT 1 FROM sys.foreign_keys WHERE name = N'FK_CorteCaja_UsuarioConteo')
BEGIN
    EXEC(N'ALTER TABLE [pos].[CortesCaja]
        ADD CONSTRAINT [FK_CorteCaja_UsuarioConteo]
        FOREIGN KEY ([UsuarioConteoId]) REFERENCES [core].[Usuarios]([UsuarioId]);');
END;

IF NOT EXISTS (SELECT 1 FROM sys.check_constraints WHERE name = N'CK_CorteCaja_ConteoAuto')
BEGIN
    EXEC(N'ALTER TABLE [pos].[CortesCaja]
        ADD CONSTRAINT [CK_CorteCaja_ConteoAuto]
        CHECK ([ConteoPendiente] = 0 OR [EsCorteAutomatico] = 1);');
END;

-- ============================================================================
-- 3. PEDIDOS DE CLIENTES: FECHA ESTIMADA OPCIONAL + NO DESCONTAR INVENTARIO
-- ============================================================================
IF COL_LENGTH(N'pos.PedidosClientes', N'DescontarInventario') IS NULL
BEGIN
    ALTER TABLE [pos].[PedidosClientes]
        ADD [DescontarInventario] BIT NOT NULL
            CONSTRAINT [DF_PedCli_DescInv] DEFAULT (1);
END;

-- Reemplazar índice si aún depende de FechaEstimadaEntrega antes de volverla NULL
IF EXISTS (
    SELECT 1
    FROM sys.indexes i
    INNER JOIN sys.index_columns ic ON ic.object_id = i.object_id AND ic.index_id = i.index_id
    INNER JOIN sys.columns c ON c.object_id = ic.object_id AND c.column_id = ic.column_id
    WHERE i.object_id = OBJECT_ID(N'pos.PedidosClientes')
      AND i.name = N'IX_PedidosClientes_SucursalEstadoFecha'
      AND c.name = N'FechaEstimadaEntrega'
)
BEGIN
    DROP INDEX [IX_PedidosClientes_SucursalEstadoFecha] ON [pos].[PedidosClientes];
END;

IF EXISTS (
    SELECT 1
    FROM sys.columns
    WHERE object_id = OBJECT_ID(N'pos.PedidosClientes')
      AND name = N'FechaEstimadaEntrega'
      AND is_nullable = 0
)
BEGIN
    ALTER TABLE [pos].[PedidosClientes]
        ALTER COLUMN [FechaEstimadaEntrega] DATE NULL;
END;

IF NOT EXISTS (
    SELECT 1
    FROM sys.indexes
    WHERE object_id = OBJECT_ID(N'pos.PedidosClientes')
      AND name = N'IX_PedidosClientes_SucursalEstadoFecha'
)
BEGIN
    CREATE NONCLUSTERED INDEX [IX_PedidosClientes_SucursalEstadoFecha]
        ON [pos].[PedidosClientes] ([SucursalId], [Estado], [FechaCreacionUtc] DESC);
END;

COMMIT TRANSACTION;
GO

-- ============================================================================
-- 4. ACTUALIZAR VISTAS DE CORTES DE CAJA Y PEDIDOS DE CLIENTES
-- ============================================================================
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
    ct.[EsCorteAutomatico],
    ct.[ConteoPendiente],
    ct.[UsuarioConteoId],
    uc.[NombreMostrar] AS [UsuarioConteoNombre],
    ct.[FechaConteoRealUtc],
    ISNULL(ap.[TotalAperturasCajon], 0) AS [TotalAperturasCajon],
    ISNULL(ap.[AperturasManuales], 0)   AS [AperturasManualesSinVenta]
FROM [pos].[CortesCaja] ct
INNER JOIN [core].[Cajas] c ON c.[CajaId] = ct.[CajaId]
INNER JOIN [core].[Usuarios] u ON u.[UsuarioId] = ct.[UsuarioCierreId]
LEFT JOIN [core].[Usuarios] uc ON uc.[UsuarioId] = ct.[UsuarioConteoId]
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
    p.[DescontarInventario],
    p.[Estado]
FROM [pos].[PedidosClientes] p
INNER JOIN [pos].[Clientes] c ON c.[ClienteId] = p.[ClienteId]
LEFT JOIN (
    SELECT [PedidoClienteId], SUM([MontoAbonado]) AS [TotalAbonado]
    FROM [pos].[AbonosPedidoCliente]
    GROUP BY [PedidoClienteId]
) a ON a.[PedidoClienteId] = p.[PedidoClienteId];
GO

PRINT N'Migración 20261204_04_cambio_corte_auto_cajon_pedidos_ticket.sql aplicada exitosamente.';
GO
