/* ============================================================================
   MIGRACIÓN INCREMENTAL IDEMPOTENTE: 20261204_05_redondeo_precios_negocios.sql
   BASE DE DATOS: TakiOneBD (SQL Server)
   CAMBIOS:
     1. [core].[Negocios]:
        - [ModoRedondeoPrecio] VARCHAR(25) NOT NULL DEFAULT ('SinRedondeo')
        - [CK_Negocios_ModoRedondeo] CHECK ([ModoRedondeoPrecio] IN (
              'SinRedondeo', 'RedondeoEntero30', 'RedondeoMedio50'))
   ============================================================================ */

USE [TakiOneBD];
GO

SET ANSI_NULLS ON;
SET QUOTED_IDENTIFIER ON;
SET XACT_ABORT ON;
GO

BEGIN TRANSACTION;

IF COL_LENGTH(N'core.Negocios', N'ModoRedondeoPrecio') IS NULL
BEGIN
    ALTER TABLE [core].[Negocios]
        ADD [ModoRedondeoPrecio] VARCHAR(25) NOT NULL
            CONSTRAINT [DF_Negocios_ModoRedondeo] DEFAULT ('SinRedondeo');
END;

IF NOT EXISTS (SELECT 1 FROM sys.check_constraints WHERE name = N'CK_Negocios_ModoRedondeo')
BEGIN
    EXEC(N'ALTER TABLE [core].[Negocios]
        ADD CONSTRAINT [CK_Negocios_ModoRedondeo]
        CHECK ([ModoRedondeoPrecio] IN (''SinRedondeo'', ''RedondeoEntero30'', ''RedondeoMedio50''));');
END;

COMMIT TRANSACTION;
GO

PRINT N'Migración 20261204_05_redondeo_precios_negocios.sql aplicada exitosamente.';
GO
