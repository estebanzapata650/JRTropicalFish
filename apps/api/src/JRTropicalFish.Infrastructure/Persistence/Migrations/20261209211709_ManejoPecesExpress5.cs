using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace JRTropicalFish.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class ManejoPecesExpress5 : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropCheckConstraint(
                name: "ck_medicamentos_dosis",
                table: "medicamentos");

            migrationBuilder.AddColumn<Guid>(
                name: "enfermedad_id",
                table: "tratamientos",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "enfermedad_id",
                table: "protocolos",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "tipo",
                table: "protocolos",
                type: "character varying(20)",
                maxLength: 20,
                nullable: false,
                defaultValue: "preventivo");

            migrationBuilder.AddColumn<Guid>(
                name: "zona_id",
                table: "protocolos",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "zona_id",
                table: "productos",
                type: "uuid",
                nullable: true);

            migrationBuilder.AlterColumn<decimal>(
                name: "dosis_cantidad",
                table: "medicamentos",
                type: "numeric(12,4)",
                precision: 12,
                scale: 4,
                nullable: true,
                oldClrType: typeof(decimal),
                oldType: "numeric(12,4)",
                oldPrecision: 12,
                oldScale: 4);

            migrationBuilder.AddColumn<string>(
                name: "kit_color",
                table: "medicamentos",
                type: "character varying(10)",
                maxLength: 10,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "tipo_producto",
                table: "medicamentos",
                type: "character varying(30)",
                maxLength: 30,
                nullable: false,
                defaultValue: "");

            // Tipo de producto de los medicamentos que ya existen, según su indicación (reportes AQUAVET), antes del CHECK.
            // Un medicamento creado a mano queda como antibacteriano (sección preventiva) para que bodega lo revise.
            migrationBuilder.Sql(
                """
                UPDATE medicamentos SET tipo_producto = CASE
                    WHEN codigo IN ('LEV15', 'FENLAK', 'MEBEN', 'PRAZI', 'METRO') THEN 'antiparasitario_interno'
                    WHEN codigo IN ('CUSO4', 'CUPRA', 'FMC') THEN 'antiparasitario_externo'
                    WHEN codigo IN ('SAL', 'STRESS') THEN 'acondicionador'
                    ELSE 'antibacteriano' END;
                ALTER TABLE medicamentos ALTER COLUMN tipo_producto DROP DEFAULT;
                """);

            migrationBuilder.AddColumn<Guid>(
                name: "zona_id",
                table: "grupos_producto",
                type: "uuid",
                nullable: true);

            migrationBuilder.CreateTable(
                name: "enfermedades",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    codigo = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    nombre = table.Column<string>(type: "character varying(150)", maxLength: 150, nullable: false),
                    agente = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: true),
                    tipo = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    organos = table.Column<string>(type: "character varying(300)", maxLength: 300, nullable: true),
                    signos = table.Column<string>(type: "character varying(1000)", maxLength: 1000, nullable: true),
                    fuente = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                    nota = table.Column<string>(type: "character varying(1000)", maxLength: 1000, nullable: true),
                    activo = table.Column<bool>(type: "boolean", nullable: false, defaultValue: true),
                    creado_en = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    actualizado_en = table.Column<DateTime>(type: "timestamp with time zone", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_enfermedades", x => x.id);
                    table.CheckConstraint("ck_enfermedades_tipo", "tipo IN ('parasito_interno', 'parasito_externo', 'bacteria', 'hongo', 'otro')");
                });

            migrationBuilder.CreateTable(
                name: "zonas_manejo",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    codigo = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    nombre = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    color = table.Column<string>(type: "character varying(10)", maxLength: 10, nullable: false),
                    horas_ayuno_vuelo = table.Column<int>(type: "integer", nullable: false),
                    temperatura_min = table.Column<decimal>(type: "numeric(4,1)", precision: 4, scale: 1, nullable: true),
                    temperatura_max = table.Column<decimal>(type: "numeric(4,1)", precision: 4, scale: 1, nullable: true),
                    ph_min = table.Column<decimal>(type: "numeric(4,2)", precision: 4, scale: 2, nullable: true),
                    ph_max = table.Column<decimal>(type: "numeric(4,2)", precision: 4, scale: 2, nullable: true),
                    descripcion = table.Column<string>(type: "character varying(1000)", maxLength: 1000, nullable: true),
                    activo = table.Column<bool>(type: "boolean", nullable: false, defaultValue: true),
                    creado_en = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    actualizado_en = table.Column<DateTime>(type: "timestamp with time zone", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_zonas_manejo", x => x.id);
                    table.CheckConstraint("ck_zonas_manejo_color", "color IN ('roja', 'amarilla', 'verde')");
                    table.CheckConstraint("ck_zonas_manejo_valores", "horas_ayuno_vuelo BETWEEN 48 AND 168 AND (temperatura_min IS NULL OR temperatura_max IS NULL OR temperatura_min <= temperatura_max) AND (ph_min IS NULL OR ph_max IS NULL OR ph_min <= ph_max)");
                });

            migrationBuilder.CreateTable(
                name: "enfermedad_medicamentos",
                columns: table => new
                {
                    enfermedad_id = table.Column<Guid>(type: "uuid", nullable: false),
                    medicamento_id = table.Column<Guid>(type: "uuid", nullable: false),
                    pauta = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                    fuente = table.Column<string>(type: "character varying(300)", maxLength: 300, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_enfermedad_medicamentos", x => new { x.enfermedad_id, x.medicamento_id });
                    table.ForeignKey(
                        name: "fk_enfermedad_medicamentos_enfermedades_enfermedad_id",
                        column: x => x.enfermedad_id,
                        principalTable: "enfermedades",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "fk_enfermedad_medicamentos_medicamentos_medicamento_id",
                        column: x => x.medicamento_id,
                        principalTable: "medicamentos",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "planes_fortalecimiento",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    zona_id = table.Column<Guid>(type: "uuid", nullable: true),
                    grupo_id = table.Column<Guid>(type: "uuid", nullable: true),
                    producto_id = table.Column<Guid>(type: "uuid", nullable: true),
                    medicamento_id = table.Column<Guid>(type: "uuid", nullable: false),
                    via = table.Column<string>(type: "character varying(10)", maxLength: 10, nullable: false),
                    cada_dias = table.Column<int>(type: "integer", nullable: false),
                    nota = table.Column<string>(type: "character varying(300)", maxLength: 300, nullable: true),
                    activo = table.Column<bool>(type: "boolean", nullable: false, defaultValue: true),
                    creado_en = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    actualizado_en = table.Column<DateTime>(type: "timestamp with time zone", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_planes_fortalecimiento", x => x.id);
                    table.CheckConstraint("ck_planes_fortalecimiento_cada", "cada_dias BETWEEN 1 AND 30");
                    table.CheckConstraint("ck_planes_fortalecimiento_destino", "(zona_id IS NOT NULL)::int + (grupo_id IS NOT NULL)::int + (producto_id IS NOT NULL)::int = 1");
                    table.CheckConstraint("ck_planes_fortalecimiento_via", "via IN ('agua', 'alimento')");
                    table.ForeignKey(
                        name: "fk_planes_fortalecimiento_grupos_producto_grupo_id",
                        column: x => x.grupo_id,
                        principalTable: "grupos_producto",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_planes_fortalecimiento_medicamentos_medicamento_id",
                        column: x => x.medicamento_id,
                        principalTable: "medicamentos",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_planes_fortalecimiento_productos_producto_id",
                        column: x => x.producto_id,
                        principalTable: "productos",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_planes_fortalecimiento_zonas_manejo_zona_id",
                        column: x => x.zona_id,
                        principalTable: "zonas_manejo",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "registros_fortalecimiento",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    acuario_id = table.Column<Guid>(type: "uuid", nullable: false),
                    plan_id = table.Column<Guid>(type: "uuid", nullable: false),
                    fecha = table.Column<DateOnly>(type: "date", nullable: false),
                    usuario_id = table.Column<Guid>(type: "uuid", nullable: true),
                    usuario_nombre = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: true),
                    registrado_en = table.Column<DateTime>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_registros_fortalecimiento", x => x.id);
                    table.ForeignKey(
                        name: "fk_registros_fortalecimiento_acuarios_acuario_id",
                        column: x => x.acuario_id,
                        principalTable: "acuarios",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_registros_fortalecimiento_planes_fortalecimiento_plan_id",
                        column: x => x.plan_id,
                        principalTable: "planes_fortalecimiento",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_registros_fortalecimiento_usuarios_usuario_id",
                        column: x => x.usuario_id,
                        principalTable: "usuarios",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "ix_tratamientos_enfermedad_id",
                table: "tratamientos",
                column: "enfermedad_id");

            migrationBuilder.CreateIndex(
                name: "ix_protocolos_enfermedad_id",
                table: "protocolos",
                column: "enfermedad_id");

            migrationBuilder.CreateIndex(
                name: "ix_protocolos_zona_id",
                table: "protocolos",
                column: "zona_id");

            migrationBuilder.AddCheckConstraint(
                name: "ck_protocolos_enfermedad",
                table: "protocolos",
                sql: "enfermedad_id IS NULL OR tipo = 'tratamiento'");

            migrationBuilder.AddCheckConstraint(
                name: "ck_protocolos_tipo",
                table: "protocolos",
                sql: "tipo IN ('preventivo', 'tratamiento', 'fortalecimiento')");

            migrationBuilder.CreateIndex(
                name: "ix_productos_zona_id",
                table: "productos",
                column: "zona_id");

            migrationBuilder.AddCheckConstraint(
                name: "ck_medicamentos_dosis",
                table: "medicamentos",
                sql: "(dosis_cantidad IS NULL OR dosis_cantidad > 0) AND dosis_base > 0 AND (dosis_maxima IS NULL OR dosis_cantidad IS NULL OR dosis_maxima >= dosis_cantidad) AND dias_retiro >= 0 AND (exposicion_minutos IS NULL OR exposicion_minutos > 0)");

            migrationBuilder.AddCheckConstraint(
                name: "ck_medicamentos_kit_color",
                table: "medicamentos",
                sql: "kit_color IS NULL OR kit_color IN ('azul', 'amarillo', 'naranja', 'morado', 'cafe', 'blanco')");

            migrationBuilder.AddCheckConstraint(
                name: "ck_medicamentos_tipo_producto",
                table: "medicamentos",
                sql: "tipo_producto IN ('antiparasitario_interno', 'antiparasitario_externo', 'antibacteriano', 'antifungico', 'vitamina', 'mineral', 'probiotico', 'acondicionador', 'sedante')");

            migrationBuilder.CreateIndex(
                name: "ix_grupos_producto_zona_id",
                table: "grupos_producto",
                column: "zona_id");

            migrationBuilder.CreateIndex(
                name: "ix_enfermedad_medicamentos_medicamento_id",
                table: "enfermedad_medicamentos",
                column: "medicamento_id");

            migrationBuilder.CreateIndex(
                name: "ix_enfermedades_codigo",
                table: "enfermedades",
                column: "codigo",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_planes_fortalecimiento_grupo_id",
                table: "planes_fortalecimiento",
                column: "grupo_id");

            migrationBuilder.CreateIndex(
                name: "ix_planes_fortalecimiento_medicamento_id",
                table: "planes_fortalecimiento",
                column: "medicamento_id");

            migrationBuilder.CreateIndex(
                name: "ix_planes_fortalecimiento_producto_id",
                table: "planes_fortalecimiento",
                column: "producto_id");

            migrationBuilder.CreateIndex(
                name: "ix_planes_fortalecimiento_zona_id",
                table: "planes_fortalecimiento",
                column: "zona_id");

            migrationBuilder.CreateIndex(
                name: "ix_registros_fortalecimiento_acuario_id_plan_id_fecha",
                table: "registros_fortalecimiento",
                columns: new[] { "acuario_id", "plan_id", "fecha" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_registros_fortalecimiento_plan_id",
                table: "registros_fortalecimiento",
                column: "plan_id");

            migrationBuilder.CreateIndex(
                name: "ix_registros_fortalecimiento_usuario_id",
                table: "registros_fortalecimiento",
                column: "usuario_id");

            migrationBuilder.CreateIndex(
                name: "ix_zonas_manejo_codigo",
                table: "zonas_manejo",
                column: "codigo",
                unique: true);

            migrationBuilder.AddForeignKey(
                name: "fk_grupos_producto_zonas_manejo_zona_id",
                table: "grupos_producto",
                column: "zona_id",
                principalTable: "zonas_manejo",
                principalColumn: "id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "fk_productos_zonas_manejo_zona_id",
                table: "productos",
                column: "zona_id",
                principalTable: "zonas_manejo",
                principalColumn: "id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "fk_protocolos_enfermedades_enfermedad_id",
                table: "protocolos",
                column: "enfermedad_id",
                principalTable: "enfermedades",
                principalColumn: "id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "fk_protocolos_zonas_manejo_zona_id",
                table: "protocolos",
                column: "zona_id",
                principalTable: "zonas_manejo",
                principalColumn: "id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "fk_tratamientos_enfermedades_enfermedad_id",
                table: "tratamientos",
                column: "enfermedad_id",
                principalTable: "enfermedades",
                principalColumn: "id",
                onDelete: ReferentialAction.Restrict);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "fk_grupos_producto_zonas_manejo_zona_id",
                table: "grupos_producto");

            migrationBuilder.DropForeignKey(
                name: "fk_productos_zonas_manejo_zona_id",
                table: "productos");

            migrationBuilder.DropForeignKey(
                name: "fk_protocolos_enfermedades_enfermedad_id",
                table: "protocolos");

            migrationBuilder.DropForeignKey(
                name: "fk_protocolos_zonas_manejo_zona_id",
                table: "protocolos");

            migrationBuilder.DropForeignKey(
                name: "fk_tratamientos_enfermedades_enfermedad_id",
                table: "tratamientos");

            migrationBuilder.DropTable(
                name: "enfermedad_medicamentos");

            migrationBuilder.DropTable(
                name: "registros_fortalecimiento");

            migrationBuilder.DropTable(
                name: "enfermedades");

            migrationBuilder.DropTable(
                name: "planes_fortalecimiento");

            migrationBuilder.DropTable(
                name: "zonas_manejo");

            migrationBuilder.DropIndex(
                name: "ix_tratamientos_enfermedad_id",
                table: "tratamientos");

            migrationBuilder.DropIndex(
                name: "ix_protocolos_enfermedad_id",
                table: "protocolos");

            migrationBuilder.DropIndex(
                name: "ix_protocolos_zona_id",
                table: "protocolos");

            migrationBuilder.DropCheckConstraint(
                name: "ck_protocolos_enfermedad",
                table: "protocolos");

            migrationBuilder.DropCheckConstraint(
                name: "ck_protocolos_tipo",
                table: "protocolos");

            migrationBuilder.DropIndex(
                name: "ix_productos_zona_id",
                table: "productos");

            migrationBuilder.DropCheckConstraint(
                name: "ck_medicamentos_dosis",
                table: "medicamentos");

            migrationBuilder.DropCheckConstraint(
                name: "ck_medicamentos_kit_color",
                table: "medicamentos");

            migrationBuilder.DropCheckConstraint(
                name: "ck_medicamentos_tipo_producto",
                table: "medicamentos");

            migrationBuilder.DropIndex(
                name: "ix_grupos_producto_zona_id",
                table: "grupos_producto");

            migrationBuilder.DropColumn(
                name: "enfermedad_id",
                table: "tratamientos");

            migrationBuilder.DropColumn(
                name: "enfermedad_id",
                table: "protocolos");

            migrationBuilder.DropColumn(
                name: "tipo",
                table: "protocolos");

            migrationBuilder.DropColumn(
                name: "zona_id",
                table: "protocolos");

            migrationBuilder.DropColumn(
                name: "zona_id",
                table: "productos");

            migrationBuilder.DropColumn(
                name: "kit_color",
                table: "medicamentos");

            migrationBuilder.DropColumn(
                name: "tipo_producto",
                table: "medicamentos");

            migrationBuilder.DropColumn(
                name: "zona_id",
                table: "grupos_producto");

            migrationBuilder.AlterColumn<decimal>(
                name: "dosis_cantidad",
                table: "medicamentos",
                type: "numeric(12,4)",
                precision: 12,
                scale: 4,
                nullable: false,
                defaultValue: 0m,
                oldClrType: typeof(decimal),
                oldType: "numeric(12,4)",
                oldPrecision: 12,
                oldScale: 4,
                oldNullable: true);

            migrationBuilder.AddCheckConstraint(
                name: "ck_medicamentos_dosis",
                table: "medicamentos",
                sql: "dosis_cantidad > 0 AND dosis_base > 0 AND (dosis_maxima IS NULL OR dosis_maxima >= dosis_cantidad) AND dias_retiro >= 0 AND (exposicion_minutos IS NULL OR exposicion_minutos > 0)");
        }
    }
}
