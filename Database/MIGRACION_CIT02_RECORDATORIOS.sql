/*
  CIT-02 - Reserva distribuida y reintentos de recordatorios.

  Migracion incremental, transaccional e idempotente para SQL Server.
  Las columnas nuevas de Recordatorio_Cita permanecen NULL en filas legadas;
  no se actualizan ni eliminan recordatorios existentes. La identidad de Cita
  se genera para filas existentes y nuevas, conservando el default NEWID().
*/
SET NOCOUNT ON;
SET XACT_ABORT ON;
SET ANSI_NULLS ON;
SET QUOTED_IDENTIFIER ON;
SET ANSI_PADDING ON;
SET ANSI_WARNINGS ON;
SET ARITHABORT ON;
SET CONCAT_NULL_YIELDS_NULL ON;
SET NUMERIC_ROUNDABORT OFF;

IF DB_NAME() <> N'SmileTrackDB'
    THROW 51002, 'CIT-02 solo puede ejecutarse en SmileTrackDB.', 1;

BEGIN TRY
    BEGIN TRANSACTION;

    IF OBJECT_ID(N'dbo.Cita', N'U') IS NULL
       OR OBJECT_ID(N'dbo.Recordatorio_Cita', N'U') IS NULL
        THROW 51002, 'No se encontro el esquema base de citas para CIT-02.', 1;

    DECLARE @columnType sysname;
    DECLARE @isNullable bit;
    DECLARE @defaultDefinition nvarchar(max);
    DECLARE @constraintDefinition nvarchar(max);

    SELECT @columnType = TYPE_NAME(c.user_type_id), @isNullable = c.is_nullable
    FROM sys.columns AS c
    WHERE c.object_id = OBJECT_ID(N'dbo.Cita')
      AND c.name = N'programacion_id';

    IF @columnType IS NULL
        EXEC(N'ALTER TABLE dbo.Cita ADD programacion_id uniqueidentifier NULL;');
    ELSE IF @columnType <> N'uniqueidentifier'
        THROW 51002, 'dbo.Cita.programacion_id tiene un tipo incompatible.', 1;

    SELECT @defaultDefinition = dc.definition
    FROM sys.default_constraints AS dc
    INNER JOIN sys.columns AS c
        ON c.object_id = dc.parent_object_id
       AND c.column_id = dc.parent_column_id
    WHERE c.object_id = OBJECT_ID(N'dbo.Cita')
      AND c.name = N'programacion_id';

    IF @defaultDefinition IS NULL
        EXEC(N'ALTER TABLE dbo.Cita ADD CONSTRAINT DF_Cita_ProgramacionId DEFAULT (NEWID()) FOR programacion_id;');
    ELSE IF LOWER(@defaultDefinition) NOT LIKE N'%newid%'
        THROW 51002, 'El default existente de dbo.Cita.programacion_id no es NEWID().', 1;

    EXEC(N'IF EXISTS (SELECT 1 FROM dbo.Cita WHERE programacion_id IS NULL)
          UPDATE dbo.Cita SET programacion_id = NEWID() WHERE programacion_id IS NULL;');

    SELECT @isNullable = c.is_nullable
    FROM sys.columns AS c
    WHERE c.object_id = OBJECT_ID(N'dbo.Cita')
      AND c.name = N'programacion_id';
    IF @isNullable = 1
        EXEC(N'ALTER TABLE dbo.Cita ALTER COLUMN programacion_id uniqueidentifier NOT NULL;');

    IF EXISTS (
        SELECT 1
        FROM (VALUES
            (N'programacion_id', N'uniqueidentifier', 0),
            (N'proximo_intento_en', N'datetime2', 7),
            (N'reserva_id', N'uniqueidentifier', 0),
            (N'reserva_hasta', N'datetime2', 7)
        ) AS expected(column_name, type_name, scale)
        LEFT JOIN sys.columns AS c
            ON c.object_id = OBJECT_ID(N'dbo.Recordatorio_Cita')
           AND c.name = expected.column_name
        WHERE c.column_id IS NOT NULL
          AND (TYPE_NAME(c.user_type_id) <> expected.type_name
               OR c.is_nullable <> 1
               OR (expected.type_name = N'datetime2' AND c.scale <> expected.scale))
    )
        THROW 51002, 'Una columna CIT-02 existente en dbo.Recordatorio_Cita tiene tipo o nulabilidad incompatibles.', 1;

    IF COL_LENGTH(N'dbo.Recordatorio_Cita', N'programacion_id') IS NULL
        EXEC(N'ALTER TABLE dbo.Recordatorio_Cita ADD programacion_id uniqueidentifier NULL;');
    IF COL_LENGTH(N'dbo.Recordatorio_Cita', N'proximo_intento_en') IS NULL
        EXEC(N'ALTER TABLE dbo.Recordatorio_Cita ADD proximo_intento_en datetime2(7) NULL;');
    IF COL_LENGTH(N'dbo.Recordatorio_Cita', N'reserva_id') IS NULL
        EXEC(N'ALTER TABLE dbo.Recordatorio_Cita ADD reserva_id uniqueidentifier NULL;');
    IF COL_LENGTH(N'dbo.Recordatorio_Cita', N'reserva_hasta') IS NULL
        EXEC(N'ALTER TABLE dbo.Recordatorio_Cita ADD reserva_hasta datetime2(7) NULL;');

    SELECT @constraintDefinition = definition
    FROM sys.check_constraints
    WHERE parent_object_id = OBJECT_ID(N'dbo.Recordatorio_Cita')
      AND name = N'CK_Recordatorio_Cita_Reserva';
    SET @constraintDefinition = LOWER(REPLACE(REPLACE(REPLACE(@constraintDefinition, N'[', N''), N']', N''), N' ', N''));
    IF @constraintDefinition IS NOT NULL
       AND (@constraintDefinition NOT LIKE N'%reserva_idisnullandreserva_hastaisnull%'
            OR @constraintDefinition NOT LIKE N'%reserva_idisnotnullandreserva_hastaisnotnull%'
            OR EXISTS (
                SELECT 1 FROM sys.check_constraints
                WHERE parent_object_id = OBJECT_ID(N'dbo.Recordatorio_Cita')
                  AND name = N'CK_Recordatorio_Cita_Reserva'
                  AND (is_disabled = 1 OR is_not_trusted = 1)
            ))
        THROW 51002, 'CK_Recordatorio_Cita_Reserva existe con una definicion incompatible.', 1;
    IF @constraintDefinition IS NULL
        EXEC(N'ALTER TABLE dbo.Recordatorio_Cita WITH CHECK ADD CONSTRAINT CK_Recordatorio_Cita_Reserva CHECK ((reserva_id IS NULL AND reserva_hasta IS NULL) OR (reserva_id IS NOT NULL AND reserva_hasta IS NOT NULL));');

    SELECT @constraintDefinition = definition
    FROM sys.check_constraints
    WHERE parent_object_id = OBJECT_ID(N'dbo.Recordatorio_Cita')
      AND name = N'CK_Recordatorio_Cita_PendienteProximoIntento';
    SET @constraintDefinition = LOWER(REPLACE(REPLACE(REPLACE(@constraintDefinition, N'[', N''), N']', N''), N' ', N''));
    IF @constraintDefinition IS NOT NULL
       AND (@constraintDefinition NOT LIKE N'%programacion_idisnull%'
            OR @constraintDefinition NOT LIKE N'%estado<>''pendiente''%'
            OR @constraintDefinition NOT LIKE N'%proximo_intento_enisnotnull%'
            OR EXISTS (
                SELECT 1 FROM sys.check_constraints
                WHERE parent_object_id = OBJECT_ID(N'dbo.Recordatorio_Cita')
                  AND name = N'CK_Recordatorio_Cita_PendienteProximoIntento'
                  AND (is_disabled = 1 OR is_not_trusted = 1)
            ))
        THROW 51002, 'CK_Recordatorio_Cita_PendienteProximoIntento existe con una definicion incompatible.', 1;
    IF @constraintDefinition IS NULL
        EXEC(N'ALTER TABLE dbo.Recordatorio_Cita WITH CHECK ADD CONSTRAINT CK_Recordatorio_Cita_PendienteProximoIntento CHECK (programacion_id IS NULL OR estado <> ''pendiente'' OR proximo_intento_en IS NOT NULL);');

    DECLARE @indexId int;
    SELECT @indexId = index_id
    FROM sys.indexes
    WHERE object_id = OBJECT_ID(N'dbo.Recordatorio_Cita')
      AND name = N'UX_Recordatorio_Cita_Programacion';

    IF @indexId IS NOT NULL
    BEGIN
        IF NOT EXISTS (
            SELECT 1 FROM sys.indexes
            WHERE object_id = OBJECT_ID(N'dbo.Recordatorio_Cita')
              AND index_id = @indexId AND is_unique = 1 AND has_filter = 1
              AND LOWER(REPLACE(REPLACE(filter_definition, N'[', N''), N']', N'')) LIKE N'%programacion_id%is not null%'
        )
           OR (SELECT COUNT(*) FROM sys.index_columns
               WHERE object_id = OBJECT_ID(N'dbo.Recordatorio_Cita')
                 AND index_id = @indexId AND key_ordinal > 0) <> 3
           OR EXISTS (
                SELECT 1
                FROM (VALUES (1, N'id_cita'), (2, N'canal'), (3, N'programacion_id')) AS expected(key_ordinal, column_name)
                LEFT JOIN sys.index_columns AS ic
                    ON ic.object_id = OBJECT_ID(N'dbo.Recordatorio_Cita')
                   AND ic.index_id = @indexId
                   AND ic.key_ordinal = expected.key_ordinal
                LEFT JOIN sys.columns AS c
                    ON c.object_id = ic.object_id
                   AND c.column_id = ic.column_id
                WHERE c.name IS NULL OR c.name <> expected.column_name
           )
            THROW 51002, 'UX_Recordatorio_Cita_Programacion existe con una definicion incompatible.', 1;
    END
    ELSE
        EXEC(N'CREATE UNIQUE NONCLUSTERED INDEX UX_Recordatorio_Cita_Programacion ON dbo.Recordatorio_Cita(id_cita, canal, programacion_id) WHERE programacion_id IS NOT NULL;');

    SELECT @indexId = index_id
    FROM sys.indexes
    WHERE object_id = OBJECT_ID(N'dbo.Recordatorio_Cita')
      AND name = N'IX_Recordatorio_Cita_Reclamo';

    IF @indexId IS NOT NULL
    BEGIN
        IF EXISTS (
            SELECT 1 FROM sys.indexes
            WHERE object_id = OBJECT_ID(N'dbo.Recordatorio_Cita')
              AND index_id = @indexId AND (is_unique = 1 OR has_filter = 1)
        )
           OR (SELECT COUNT(*) FROM sys.index_columns
               WHERE object_id = OBJECT_ID(N'dbo.Recordatorio_Cita')
                 AND index_id = @indexId AND key_ordinal > 0) <> 4
           OR EXISTS (
                SELECT 1
                FROM (VALUES
                    (1, N'estado'),
                    (2, N'proximo_intento_en'),
                    (3, N'reserva_hasta'),
                    (4, N'id_recordatorio')
                ) AS expected(key_ordinal, column_name)
                LEFT JOIN sys.index_columns AS ic
                    ON ic.object_id = OBJECT_ID(N'dbo.Recordatorio_Cita')
                   AND ic.index_id = @indexId
                   AND ic.key_ordinal = expected.key_ordinal
                LEFT JOIN sys.columns AS c
                    ON c.object_id = ic.object_id
                   AND c.column_id = ic.column_id
                WHERE c.name IS NULL OR c.name <> expected.column_name
           )
            THROW 51002, 'IX_Recordatorio_Cita_Reclamo existe con una definicion incompatible.', 1;
    END
    ELSE
        EXEC(N'CREATE NONCLUSTERED INDEX IX_Recordatorio_Cita_Reclamo ON dbo.Recordatorio_Cita(estado, proximo_intento_en, reserva_hasta, id_recordatorio);');

    COMMIT TRANSACTION;
END TRY
BEGIN CATCH
    IF XACT_STATE() <> 0
        ROLLBACK TRANSACTION;
    THROW;
END CATCH;

EXEC(N'SELECT
    (SELECT COUNT_BIG(*) FROM dbo.Recordatorio_Cita WHERE programacion_id IS NULL) AS recordatorios_legados_sin_programacion,
    (SELECT COUNT_BIG(*) FROM dbo.Cita WHERE programacion_id IS NULL) AS citas_sin_programacion;');
