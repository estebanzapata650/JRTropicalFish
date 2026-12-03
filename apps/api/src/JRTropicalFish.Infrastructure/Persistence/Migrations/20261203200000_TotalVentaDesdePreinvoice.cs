using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace JRTropicalFish.Infrastructure.Persistence.Migrations
{
    /// <summary>
    /// Desde que el cliente aprueba la preinvoice, el total de la venta (USD) es el de la preinvoice con flete y cargos, no
    /// solo el de las especies de la cotización: es lo que el cliente paga y contra lo que se miden los abonos. Al emitir la
    /// factura, el total pasa a ser el de la factura (sp_embarque_sincronizar_crm).
    /// </summary>
    public partial class TotalVentaDesdePreinvoice : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql(
                """
                CREATE PROCEDURE sp_embarque_total_preinvoice(p_id uuid, p_total numeric, p_fecha timestamptz)
                LANGUAGE plpgsql AS $$
                DECLARE v_venta uuid;
                BEGIN
                    SELECT venta_id INTO v_venta FROM embarques WHERE id = p_id AND factura_numero IS NULL;
                    IF v_venta IS NULL THEN RETURN; END IF;
                    UPDATE ventas SET total = p_total, actualizado_en = p_fecha
                    WHERE id = v_venta AND moneda = 'USD' AND total IS DISTINCT FROM p_total;
                    CALL sp_venta_pago_recalcular(v_venta);
                END;
                $$;
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("DROP PROCEDURE IF EXISTS sp_embarque_total_preinvoice(uuid, numeric, timestamptz);");
        }
    }
}
