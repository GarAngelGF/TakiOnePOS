/* ============================================================================
   MIGRACIÓN: 20261128_01_mp_oauth_pkce_point.sql
   BASE DE DATOS: TakiOneBD (SQL Server | EF Core Database-First | 3FN)
   OBJETIVO:
     1. Endurecer OAuth 2.0 + PKCE (S256) + Refresh Token + validación RedirectUri
     2. Normalizar Stores ([mp].[SucursalesMp]) y POS ([mp].[CajasPosMp]) en 3FN
     3. Soportar modos de operación PDV, SELF_SERVICE y STANDALONE en Point
     4. Preparar [mp].[IntencionesPago] para Orders API (/v1/orders, ORD/PAY ids)
     5. Agregar auditoría inmutable ([mp].[AuditoriaEventos]) sin secretos
   ============================================================================ */

USE [TakiOneBD];
GO

SET ANSI_NULLS ON;
SET QUOTED_IDENTIFIER ON;
SET XACT_ABORT ON;
GO

BEGIN TRANSACTION;

-- ============================================================================
-- 1. Ampliar [mp].[OAuthSesiones]
-- ============================================================================
IF COL_LENGTH(N'mp.OAuthSesiones', N'SessionId') IS NULL
    ALTER TABLE [mp].[OAuthSesiones]
        ADD [SessionId] UNIQUEIDENTIFIER NOT NULL
            CONSTRAINT [DF_MpOAuth_SessionId] DEFAULT (NEWSEQUENTIALID());

IF COL_LENGTH(N'mp.OAuthSesiones', N'RedirectUri') IS NULL
    ALTER TABLE [mp].[OAuthSesiones]
        ADD [RedirectUri] NVARCHAR(500) NOT NULL
            CONSTRAINT [DF_MpOAuth_RedirectUri] DEFAULT (N'');

IF COL_LENGTH(N'mp.OAuthSesiones', N'AlgoritmoCifrado') IS NULL
    ALTER TABLE [mp].[OAuthSesiones]
        ADD [AlgoritmoCifrado] VARCHAR(30) NOT NULL
            CONSTRAINT [DF_MpOAuth_Alg] DEFAULT ('AES256-GCM');

IF COL_LENGTH(N'mp.OAuthSesiones', N'KeyVersion') IS NULL
    ALTER TABLE [mp].[OAuthSesiones]
        ADD [KeyVersion] VARCHAR(40) NOT NULL
            CONSTRAINT [DF_MpOAuth_KeyVer] DEFAULT ('v1');

IF COL_LENGTH(N'mp.OAuthSesiones', N'EquipoOrigen') IS NULL
    ALTER TABLE [mp].[OAuthSesiones]
        ADD [EquipoOrigen] NVARCHAR(100) NULL;

IF COL_LENGTH(N'mp.OAuthSesiones', N'MpUserIdResultado') IS NULL
    ALTER TABLE [mp].[OAuthSesiones]
        ADD [MpUserIdResultado] BIGINT NULL;

IF COL_LENGTH(N'mp.OAuthSesiones', N'CodigoError') IS NULL
    ALTER TABLE [mp].[OAuthSesiones]
        ADD [CodigoError] VARCHAR(60) NULL;

IF COL_LENGTH(N'mp.OAuthSesiones', N'MensajeError') IS NULL
    ALTER TABLE [mp].[OAuthSesiones]
        ADD [MensajeError] NVARCHAR(300) NULL;

IF NOT EXISTS (
    SELECT 1 FROM sys.indexes
    WHERE name = N'UQ_MpOAuthSesiones_SessionId'
      AND object_id = OBJECT_ID(N'mp.OAuthSesiones')
)
BEGIN
    EXEC(N'CREATE UNIQUE NONCLUSTERED INDEX [UQ_MpOAuthSesiones_SessionId] ON [mp].[OAuthSesiones] ([SessionId]);');
END;

IF EXISTS (SELECT 1 FROM sys.check_constraints WHERE name = N'CK_MpOAuth_Estado')
    ALTER TABLE [mp].[OAuthSesiones] DROP CONSTRAINT [CK_MpOAuth_Estado];

EXEC(N'ALTER TABLE [mp].[OAuthSesiones] ADD CONSTRAINT [CK_MpOAuth_Estado] CHECK ([Estado] IN (''PENDIENTE'', ''PROCESANDO'', ''COMPLETADA'', ''EXPIRADA'', ''CANCELADA'', ''ERROR''));');

-- ============================================================================
-- 2. Ampliar [mp].[CuentasVinculadas]
-- ============================================================================
IF COL_LENGTH(N'mp.CuentasVinculadas', N'SiteId') IS NULL
    ALTER TABLE [mp].[CuentasVinculadas]
        ADD [SiteId] VARCHAR(10) NULL;

IF COL_LENGTH(N'mp.CuentasVinculadas', N'PublicKey') IS NULL
    ALTER TABLE [mp].[CuentasVinculadas]
        ADD [PublicKey] VARCHAR(120) NULL;

IF COL_LENGTH(N'mp.CuentasVinculadas', N'LiveMode') IS NULL
    ALTER TABLE [mp].[CuentasVinculadas]
        ADD [LiveMode] BIT NOT NULL
            CONSTRAINT [DF_MpCta_LiveMode] DEFAULT (0);

IF COL_LENGTH(N'mp.CuentasVinculadas', N'AlgoritmoCifrado') IS NULL
    ALTER TABLE [mp].[CuentasVinculadas]
        ADD [AlgoritmoCifrado] VARCHAR(30) NOT NULL
            CONSTRAINT [DF_MpCta_Alg] DEFAULT ('AES256-GCM');

IF COL_LENGTH(N'mp.CuentasVinculadas', N'KeyVersion') IS NULL
    ALTER TABLE [mp].[CuentasVinculadas]
        ADD [KeyVersion] VARCHAR(40) NOT NULL
            CONSTRAINT [DF_MpCta_KeyVer] DEFAULT ('v1');

IF COL_LENGTH(N'mp.CuentasVinculadas', N'FechaAutorizacionUtc') IS NULL
    ALTER TABLE [mp].[CuentasVinculadas]
        ADD [FechaAutorizacionUtc] DATETIME2(0) NOT NULL
            CONSTRAINT [DF_MpCta_FecAut] DEFAULT (SYSUTCDATETIME());

IF COL_LENGTH(N'mp.CuentasVinculadas', N'RefreshTokenExpiraEnUtc') IS NULL
    ALTER TABLE [mp].[CuentasVinculadas]
        ADD [RefreshTokenExpiraEnUtc] DATETIME2(0) NULL;

IF COL_LENGTH(N'mp.CuentasVinculadas', N'FechaRevocacionUtc') IS NULL
    ALTER TABLE [mp].[CuentasVinculadas]
        ADD [FechaRevocacionUtc] DATETIME2(0) NULL;

IF COL_LENGTH(N'mp.CuentasVinculadas', N'IntentosRefreshFallidos') IS NULL
    ALTER TABLE [mp].[CuentasVinculadas]
        ADD [IntentosRefreshFallidos] TINYINT NOT NULL
            CONSTRAINT [DF_MpCta_RefFail] DEFAULT (0);

IF COL_LENGTH(N'mp.CuentasVinculadas', N'UltimoErrorRefresh') IS NULL
    ALTER TABLE [mp].[CuentasVinculadas]
        ADD [UltimoErrorRefresh] NVARCHAR(300) NULL;

IF EXISTS (SELECT 1 FROM sys.check_constraints WHERE name = N'CK_MpCta_Estado')
    ALTER TABLE [mp].[CuentasVinculadas] DROP CONSTRAINT [CK_MpCta_Estado];

IF EXISTS (
    SELECT 1 FROM sys.indexes
    WHERE name = N'UX_MpCuentasVinculadas_UnaActivaPorNegocio'
      AND object_id = OBJECT_ID(N'mp.CuentasVinculadas')
)
    DROP INDEX [UX_MpCuentasVinculadas_UnaActivaPorNegocio] ON [mp].[CuentasVinculadas];

ALTER TABLE [mp].[CuentasVinculadas]
    ALTER COLUMN [EstadoVinculacion] VARCHAR(30) NOT NULL;

EXEC(N'ALTER TABLE [mp].[CuentasVinculadas] ADD CONSTRAINT [CK_MpCta_Estado] CHECK ([EstadoVinculacion] IN (''ACTIVA'', ''POR_EXPIRAR'', ''TOKEN_EXPIRADO'', ''PENDIENTE_REAUTORIZACION'', ''REVOCADA'', ''DESVINCULADA'', ''ERROR''));');

EXEC(N'CREATE UNIQUE NONCLUSTERED INDEX [UX_MpCuentasVinculadas_UnaActivaPorNegocio] ON [mp].[CuentasVinculadas] ([NegocioId]) WHERE [EstadoVinculacion] = ''ACTIVA'';');

-- ============================================================================
-- 3. Normalizar Sucursales de Mercado Pago ([mp].[SucursalesMp])
-- ============================================================================
IF OBJECT_ID(N'mp.SucursalesMp', N'U') IS NULL
BEGIN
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
END;

-- ============================================================================
-- 4. Normalizar Cajas/POS de Mercado Pago ([mp].[CajasPosMp])
-- ============================================================================
IF OBJECT_ID(N'mp.CajasPosMp', N'U') IS NULL
BEGIN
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
END;

-- ============================================================================
-- 5. Ampliar [mp].[TerminalesPoint] (ExternalId, SELF_SERVICE, Onboarding)
-- ============================================================================
IF COL_LENGTH(N'mp.TerminalesPoint', N'ExternalId') IS NULL
    ALTER TABLE [mp].[TerminalesPoint]
        ADD [ExternalId] VARCHAR(64) NULL;

IF COL_LENGTH(N'mp.TerminalesPoint', N'NumeroSerie') IS NULL
    ALTER TABLE [mp].[TerminalesPoint]
        ADD [NumeroSerie] VARCHAR(80) NULL;

IF COL_LENGTH(N'mp.TerminalesPoint', N'ModeloDispositivo') IS NULL
    ALTER TABLE [mp].[TerminalesPoint]
        ADD [ModeloDispositivo] VARCHAR(60) NULL;

IF COL_LENGTH(N'mp.TerminalesPoint', N'EstadoOnboarding') IS NULL
    ALTER TABLE [mp].[TerminalesPoint]
        ADD [EstadoOnboarding] VARCHAR(25) NOT NULL
            CONSTRAINT [DF_MpTerm_Onb] DEFAULT ('PENDIENTE_APP_MP');

IF COL_LENGTH(N'mp.TerminalesPoint', N'FechaVinculacionUtc') IS NULL
    ALTER TABLE [mp].[TerminalesPoint]
        ADD [FechaVinculacionUtc] DATETIME2(0) NOT NULL
            CONSTRAINT [DF_MpTerm_FecVinc] DEFAULT (SYSUTCDATETIME());

IF EXISTS (SELECT 1 FROM sys.check_constraints WHERE name = N'CK_MpTerm_Modo')
    ALTER TABLE [mp].[TerminalesPoint] DROP CONSTRAINT [CK_MpTerm_Modo];

EXEC(N'ALTER TABLE [mp].[TerminalesPoint] ADD CONSTRAINT [CK_MpTerm_Modo] CHECK ([ModoOperacion] IN (''PDV'', ''SELF_SERVICE'', ''STANDALONE''));');

IF NOT EXISTS (SELECT 1 FROM sys.check_constraints WHERE name = N'CK_MpTerm_EstadoOnboarding')
    EXEC(N'ALTER TABLE [mp].[TerminalesPoint] ADD CONSTRAINT [CK_MpTerm_EstadoOnboarding] CHECK ([EstadoOnboarding] IN (''PENDIENTE_APP_MP'', ''VINCULADA_POS'', ''MODO_INTEGRADO_ACTIVO'', ''INACTIVA''));');

IF NOT EXISTS (SELECT 1 FROM sys.foreign_keys WHERE name = N'FK_MpTerm_PosMp')
    EXEC(N'ALTER TABLE [mp].[TerminalesPoint] ADD CONSTRAINT [FK_MpTerm_PosMp] FOREIGN KEY ([PosIdMp]) REFERENCES [mp].[CajasPosMp]([PosIdMp]);');

-- ============================================================================
-- 6. Migrar [mp].[IntencionesPago] para soportar Orders API (/v1/orders)
-- ============================================================================
IF COL_LENGTH(N'mp.IntencionesPago', N'MpOrderId') IS NULL
    ALTER TABLE [mp].[IntencionesPago]
        ADD [MpOrderId] VARCHAR(80) NULL;

IF COL_LENGTH(N'mp.IntencionesPago', N'MpOrderPaymentId') IS NULL
    ALTER TABLE [mp].[IntencionesPago]
        ADD [MpOrderPaymentId] VARCHAR(80) NULL;

IF COL_LENGTH(N'mp.IntencionesPago', N'ApiVersion') IS NULL
    ALTER TABLE [mp].[IntencionesPago]
        ADD [ApiVersion] VARCHAR(20) NOT NULL
            CONSTRAINT [DF_MpInt_ApiVer] DEFAULT ('ORDERS_V1');

IF EXISTS (SELECT 1 FROM sys.check_constraints WHERE name = N'CK_MpInt_Estado')
    ALTER TABLE [mp].[IntencionesPago] DROP CONSTRAINT [CK_MpInt_Estado];

EXEC(N'ALTER TABLE [mp].[IntencionesPago] ADD CONSTRAINT [CK_MpInt_Estado] CHECK ([Estado] IN (''CREADA'', ''OPEN'', ''ON_TERMINAL'', ''AT_TERMINAL'', ''ACTION_REQUIRED'', ''PROCESSING'', ''PROCESSED'', ''FINISHED'', ''CANCELED'', ''ABANDONED'', ''EXPIRED'', ''FAILED'', ''REFUNDED'', ''ERROR'', ''TIMEOUT''));');

IF EXISTS (SELECT 1 FROM sys.check_constraints WHERE name = N'CK_MpInt_AprobadoConPaymentId')
    ALTER TABLE [mp].[IntencionesPago] DROP CONSTRAINT [CK_MpInt_AprobadoConPaymentId];

EXEC(N'ALTER TABLE [mp].[IntencionesPago] ADD CONSTRAINT [CK_MpInt_AprobadoConPaymentId] CHECK ([Estado] <> ''FINISHED'' OR [MpPaymentId] IS NOT NULL OR [MpOrderPaymentId] IS NOT NULL);');

IF NOT EXISTS (
    SELECT 1 FROM sys.indexes
    WHERE name = N'UX_MpIntencionesPago_MpOrderId'
      AND object_id = OBJECT_ID(N'mp.IntencionesPago')
)
BEGIN
    EXEC(N'CREATE UNIQUE NONCLUSTERED INDEX [UX_MpIntencionesPago_MpOrderId] ON [mp].[IntencionesPago] ([MpOrderId]) WHERE [MpOrderId] IS NOT NULL;');
END;

-- ============================================================================
-- 7. Auditoría inmutable de OAuth y Point ([mp].[AuditoriaEventos])
-- ============================================================================
IF OBJECT_ID(N'mp.AuditoriaEventos', N'U') IS NULL
BEGIN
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

    CREATE NONCLUSTERED INDEX [IX_MpAuditoriaEventos_NegocioFecha]
        ON [mp].[AuditoriaEventos] ([NegocioId], [FechaEventoUtc] DESC);
END;

COMMIT TRANSACTION;
GO
