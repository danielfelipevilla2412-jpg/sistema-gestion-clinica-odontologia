/* Admite el evento que registra RecordatorioCitaService al enviar un correo. */
SET XACT_ABORT ON;
BEGIN TRANSACTION;

IF EXISTS (
    SELECT 1 FROM sys.check_constraints
    WHERE parent_object_id = OBJECT_ID(N'dbo.Auditoria')
      AND name = N'CK_Auditoria_Accion'
      AND definition NOT LIKE N'%EMAIL_RECORDATORIO%'
)
BEGIN
    ALTER TABLE dbo.Auditoria DROP CONSTRAINT CK_Auditoria_Accion;
    ALTER TABLE dbo.Auditoria WITH CHECK ADD CONSTRAINT CK_Auditoria_Accion
        CHECK (accion IN ('SELECT', 'DELETE', 'UPDATE', 'INSERT', 'EMAIL_RECORDATORIO'));
END;

COMMIT TRANSACTION;
