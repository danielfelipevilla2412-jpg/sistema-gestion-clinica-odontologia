/* Alinea la restriccion nombrada del esquema base con los eventos de citas. */
SET XACT_ABORT ON;
BEGIN TRANSACTION;

IF EXISTS (
    SELECT 1
    FROM sys.check_constraints
    WHERE parent_object_id = OBJECT_ID(N'dbo.Notificacion')
      AND name = N'CK_Notificacion_tipo'
      AND (definition NOT LIKE N'%cita_rechazada%' OR definition NOT LIKE N'%lista_espera_asignada%'
           OR definition NOT LIKE N'%cambio_profesional%' OR definition NOT LIKE N'%cancelacion_emergencia%')
)
BEGIN
    ALTER TABLE dbo.Notificacion DROP CONSTRAINT CK_Notificacion_tipo;
    ALTER TABLE dbo.Notificacion WITH CHECK ADD CONSTRAINT CK_Notificacion_tipo
        CHECK (tipo IN ('cambio_estado', 'recordatorio', 'confirmacion', 'cancelacion',
                        'mensaje', 'alerta', 'factura', 'pago',
                        'cita_rechazada', 'lista_espera_asignada', 'cambio_profesional', 'cancelacion_emergencia'));
END;

COMMIT TRANSACTION;
