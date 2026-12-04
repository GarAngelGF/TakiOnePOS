/* ============================================================================
   MIGRACIÓN INCREMENTAL IDEMPOTENTE: 20261204_03_subdeptos_general_sin_gastos_recurrentes.sql
   BASE DE DATOS: TakiOneBD (SQL Server)
   CAMBIOS:
     1. Subdepartamentos en [inv].[Departamentos] (máximo 1 subnivel: DepartamentoPadreId +
        UQ_Departamentos_NegocioNombre + CK_Departamentos_NoAutoPadre +
        TR_Departamentos_MaxUnNivelSubdepartamento).
     2. Columna [DescripcionPersonalizada] NVARCHAR(150) NULL en [pos].[DetalleVentas]
        para cargos rápidos ("General" con descripción opcional).
     3. Asegurar departamento base 'General' y producto de sistema 'GENERAL' en negocios existentes.
     4. Eliminación completa de Gastos Recurrentes:
        - Reclasificar ReferenciaTipo = 'GASTO_RECURRENTE' -> 'MANUAL'
        - Quitar CK_MovCaja_RecurrenteSoloGasto, IX_MovimientosCaja_GastoRecurrente,
          FK_MovCaja_GastoRecurrente, columna [GastoRecurrenteId] y actualizar CK_MovCaja_RefTipo
        - Eliminar vista [pos].[vw_GastosRecurrentesPendientes] y tabla [pos].[GastosRecurrentes]
   ============================================================================ */

USE [TakiOneBD];
GO

SET ANSI_NULLS ON;
SET QUOTED_IDENTIFIER ON;
SET XACT_ABORT ON;
GO

BEGIN TRANSACTION;

-- ============================================================================
-- 1. SUBDEPARTAMENTOS EN [inv].[Departamentos] (MÁXIMO 1 SUBNIVEL)
-- ============================================================================
IF COL_LENGTH(N'inv.Departamentos', N'DepartamentoPadreId') IS NULL
BEGIN
    ALTER TABLE [inv].[Departamentos]
        ADD [DepartamentoPadreId] INT NULL;
END;

IF NOT EXISTS (SELECT 1 FROM sys.foreign_keys WHERE name = N'FK_Departamentos_Padre')
BEGIN
    EXEC(N'ALTER TABLE [inv].[Departamentos]
        ADD CONSTRAINT [FK_Departamentos_Padre]
        FOREIGN KEY ([DepartamentoPadreId]) REFERENCES [inv].[Departamentos]([DepartamentoId]);');
END;

IF NOT EXISTS (SELECT 1 FROM sys.check_constraints WHERE name = N'CK_Departamentos_NoAutoPadre')
BEGIN
    EXEC(N'ALTER TABLE [inv].[Departamentos]
        ADD CONSTRAINT [CK_Departamentos_NoAutoPadre]
        CHECK ([DepartamentoPadreId] IS NULL OR [DepartamentoPadreId] <> [DepartamentoId]);');
END;

-- Reemplazar UQ_Departamentos_NegocioNombre para incluir [DepartamentoPadreId]
IF EXISTS (
    SELECT 1
    FROM sys.key_constraints kc
    WHERE kc.name = N'UQ_Departamentos_NegocioNombre'
      AND kc.parent_object_id = OBJECT_ID(N'inv.Departamentos')
)
BEGIN
    IF NOT EXISTS (
        SELECT 1
        FROM sys.index_columns ic
        INNER JOIN sys.indexes i ON i.object_id = ic.object_id AND i.index_id = ic.index_id
        INNER JOIN sys.columns c ON c.object_id = ic.object_id AND c.column_id = ic.column_id
        WHERE i.object_id = OBJECT_ID(N'inv.Departamentos')
          AND i.name = N'UQ_Departamentos_NegocioNombre'
          AND c.name = N'DepartamentoPadreId'
    )
    BEGIN
        ALTER TABLE [inv].[Departamentos] DROP CONSTRAINT [UQ_Departamentos_NegocioNombre];
    END;
END;

IF NOT EXISTS (
    SELECT 1
    FROM sys.key_constraints kc
    WHERE kc.name = N'UQ_Departamentos_NegocioNombre'
      AND kc.parent_object_id = OBJECT_ID(N'inv.Departamentos')
)
BEGIN
    EXEC(N'ALTER TABLE [inv].[Departamentos]
        ADD CONSTRAINT [UQ_Departamentos_NegocioNombre]
        UNIQUE ([NegocioId], [DepartamentoPadreId], [Nombre]);');
END;

IF NOT EXISTS (
    SELECT 1 FROM sys.indexes
    WHERE object_id = OBJECT_ID(N'inv.Departamentos') AND name = N'IX_Departamentos_Padre'
)
BEGIN
    EXEC(N'CREATE NONCLUSTERED INDEX [IX_Departamentos_Padre]
        ON [inv].[Departamentos] ([NegocioId], [DepartamentoPadreId], [OrdenVisual]);');
END;

-- ============================================================================
-- 2. COLUMNA [DescripcionPersonalizada] EN [pos].[DetalleVentas]
-- ============================================================================
IF COL_LENGTH(N'pos.DetalleVentas', N'DescripcionPersonalizada') IS NULL
BEGIN
    ALTER TABLE [pos].[DetalleVentas]
        ADD [DescripcionPersonalizada] NVARCHAR(150) NULL;
END;

-- ============================================================================
-- 3. ASEGURAR DEPARTAMENTO 'General' Y PRODUCTO SISTEMA 'GENERAL' SI HAY NEGOCIO
-- ============================================================================
DECLARE @NegocioPrincipalId INT;
SELECT TOP (1) @NegocioPrincipalId = [NegocioId]
FROM [core].[Negocios]
WHERE [Activo] = 1
ORDER BY [NegocioId];

IF @NegocioPrincipalId IS NOT NULL
BEGIN
    DECLARE @DeptoGeneralId INT = NULL;
    DECLARE @SqlLookupDepto NVARCHAR(MAX) = N'
        SELECT TOP (1) @OutDeptoId = [DepartamentoId]
        FROM [inv].[Departamentos]
        WHERE [NegocioId] = @NegId
          AND [DepartamentoPadreId] IS NULL
          AND [Nombre] = N''General'';';

    EXEC sp_executesql @SqlLookupDepto, N'@NegId INT, @OutDeptoId INT OUTPUT', @NegId = @NegocioPrincipalId, @OutDeptoId = @DeptoGeneralId OUTPUT;

    IF @DeptoGeneralId IS NULL
    BEGIN
        DECLARE @SqlInsertDepto NVARCHAR(MAX) = N'
            INSERT INTO [inv].[Departamentos] ([NegocioId], [DepartamentoPadreId], [Nombre], [Descripcion], [ColorTarjetaHex], [OrdenVisual], [Activo])
            VALUES (@NegId, NULL, N''General'', N''Departamento base para cargos generales'', ''#F1F5F9'', 999, 1);';

        EXEC sp_executesql @SqlInsertDepto, N'@NegId INT', @NegId = @NegocioPrincipalId;
        EXEC sp_executesql @SqlLookupDepto, N'@NegId INT, @OutDeptoId INT OUTPUT', @NegId = @NegocioPrincipalId, @OutDeptoId = @DeptoGeneralId OUTPUT;
    END;

    IF @DeptoGeneralId IS NOT NULL
       AND NOT EXISTS (SELECT 1 FROM [inv].[Productos] WHERE [CodigoProducto] = 'GENERAL')
    BEGIN
        INSERT INTO [inv].[Productos] (
            [CodigoProducto], [NegocioId], [DepartamentoId], [Nombre], [Descripcion],
            [TipoCodigoBarras], [CodigoAutogenerado], [EsServicio], [ControlaStock],
            [UnidadMedida], [CostoCompra], [PrecioVenta], [ColorTarjetaHex], [PermiteVentaPorMonto], [Activo]
        )
        VALUES (
            'GENERAL', @NegocioPrincipalId, @DeptoGeneralId, N'Producto General',
            N'Cargo rápido o artículo no registrado desde calculadora / POS',
            'INTERNO', 0, 1, 0,
            'SRV', 0.00, 0.00, '#F1F5F9', 1, 1
        );
    END;
END;

-- ============================================================================
-- 4. ELIMINACIÓN COMPLETA DE GASTOS RECURRENTES
-- ============================================================================
IF OBJECT_ID(N'pos.vw_GastosRecurrentesPendientes', N'V') IS NOT NULL
    DROP VIEW [pos].[vw_GastosRecurrentesPendientes];

-- Reclasificar referencias históricas a 'MANUAL' antes de actualizar CK_MovCaja_RefTipo
IF OBJECT_ID(N'pos.MovimientosCaja', N'U') IS NOT NULL
BEGIN
    UPDATE [pos].[MovimientosCaja]
    SET [ReferenciaTipo] = 'MANUAL'
    WHERE [ReferenciaTipo] = 'GASTO_RECURRENTE';

    IF EXISTS (SELECT 1 FROM sys.check_constraints WHERE name = N'CK_MovCaja_RecurrenteSoloGasto')
        ALTER TABLE [pos].[MovimientosCaja] DROP CONSTRAINT [CK_MovCaja_RecurrenteSoloGasto];

    IF EXISTS (SELECT 1 FROM sys.indexes WHERE object_id = OBJECT_ID(N'pos.MovimientosCaja') AND name = N'IX_MovimientosCaja_GastoRecurrente')
        DROP INDEX [IX_MovimientosCaja_GastoRecurrente] ON [pos].[MovimientosCaja];

    IF EXISTS (SELECT 1 FROM sys.foreign_keys WHERE name = N'FK_MovCaja_GastoRecurrente')
        ALTER TABLE [pos].[MovimientosCaja] DROP CONSTRAINT [FK_MovCaja_GastoRecurrente];

    IF COL_LENGTH(N'pos.MovimientosCaja', N'GastoRecurrenteId') IS NOT NULL
        ALTER TABLE [pos].[MovimientosCaja] DROP COLUMN [GastoRecurrenteId];

    IF EXISTS (SELECT 1 FROM sys.check_constraints WHERE name = N'CK_MovCaja_RefTipo')
        ALTER TABLE [pos].[MovimientosCaja] DROP CONSTRAINT [CK_MovCaja_RefTipo];

    ALTER TABLE [pos].[MovimientosCaja]
        ADD CONSTRAINT [CK_MovCaja_RefTipo] CHECK (
            [ReferenciaTipo] IS NULL OR [ReferenciaTipo] IN ('VENTA', 'ABONO_PEDIDO', 'COMPRA', 'DEVOLUCION', 'MANUAL')
        );
END;

IF OBJECT_ID(N'pos.GastosRecurrentes', N'U') IS NOT NULL
    DROP TABLE [pos].[GastosRecurrentes];

COMMIT TRANSACTION;
GO

-- ============================================================================
-- 5. TRIGGER DE MÁXIMO 1 SUBNIVEL EN [inv].[Departamentos]
-- ============================================================================
CREATE OR ALTER TRIGGER [inv].[TR_Departamentos_MaxUnNivelSubdepartamento]
ON [inv].[Departamentos]
AFTER INSERT, UPDATE
AS
BEGIN
    SET NOCOUNT ON;

    -- 5.1 El padre debe pertenecer al mismo negocio
    IF EXISTS (
        SELECT 1
        FROM inserted i
        INNER JOIN [inv].[Departamentos] p ON p.[DepartamentoId] = i.[DepartamentoPadreId]
        WHERE i.[DepartamentoPadreId] IS NOT NULL
          AND p.[NegocioId] <> i.[NegocioId]
    )
    BEGIN
        RAISERROR(N'El departamento padre debe pertenecer al mismo negocio.', 16, 1);
        ROLLBACK TRANSACTION;
        RETURN;
    END;

    -- 5.2 No se permite crear un subdepartamento dentro de otro subdepartamento
    IF EXISTS (
        SELECT 1
        FROM inserted i
        INNER JOIN [inv].[Departamentos] p ON p.[DepartamentoId] = i.[DepartamentoPadreId]
        WHERE i.[DepartamentoPadreId] IS NOT NULL
          AND p.[DepartamentoPadreId] IS NOT NULL
    )
    BEGIN
        RAISERROR(N'No se permite crear un subdepartamento dentro de otro subdepartamento (profundidad máxima: 1 subnivel).', 16, 1);
        ROLLBACK TRANSACTION;
        RETURN;
    END;

    -- 5.3 Un departamento que ya tiene subdepartamentos hijos no puede convertirse en subdepartamento
    IF EXISTS (
        SELECT 1
        FROM inserted i
        INNER JOIN [inv].[Departamentos] h ON h.[DepartamentoPadreId] = i.[DepartamentoId]
        WHERE i.[DepartamentoPadreId] IS NOT NULL
    )
    BEGIN
        RAISERROR(N'Un departamento que ya tiene subdepartamentos no puede convertirse en subdepartamento.', 16, 1);
        ROLLBACK TRANSACTION;
        RETURN;
    END;
END;
GO
