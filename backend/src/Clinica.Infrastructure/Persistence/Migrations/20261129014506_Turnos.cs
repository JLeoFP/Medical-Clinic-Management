using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Clinica.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class Turnos : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "turnos",
                schema: "clinica",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    paciente_id = table.Column<Guid>(type: "uuid", nullable: false),
                    medico_id = table.Column<Guid>(type: "uuid", nullable: false),
                    tipo_atendimento_id = table.Column<Guid>(type: "uuid", nullable: false),
                    inicio = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    fim = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    status = table.Column<string>(type: "character varying(15)", maxLength: 15, nullable: false),
                    origem = table.Column<string>(type: "character varying(10)", maxLength: 10, nullable: false),
                    cancelado_em = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    motivo_cancelamento = table.Column<string>(type: "character varying(250)", maxLength: 250, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_turnos", x => x.id);
                    table.CheckConstraint("ck_turnos_origem", "origem in ('Recepcao','Portal')");
                    table.CheckConstraint("ck_turnos_status", "status in ('Agendado','Cancelado','Atendido')");
                    table.ForeignKey(
                        name: "FK_turnos_medicos_medico_id",
                        column: x => x.medico_id,
                        principalSchema: "clinica",
                        principalTable: "medicos",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_turnos_pacientes_paciente_id",
                        column: x => x.paciente_id,
                        principalSchema: "clinica",
                        principalTable: "pacientes",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_turnos_tipos_atendimento_tipo_atendimento_id",
                        column: x => x.tipo_atendimento_id,
                        principalSchema: "clinica",
                        principalTable: "tipos_atendimento",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_turnos_inicio",
                schema: "clinica",
                table: "turnos",
                column: "inicio");

            migrationBuilder.CreateIndex(
                name: "IX_turnos_paciente_id_inicio",
                schema: "clinica",
                table: "turnos",
                columns: new[] { "paciente_id", "inicio" });

            migrationBuilder.CreateIndex(
                name: "IX_turnos_tipo_atendimento_id",
                schema: "clinica",
                table: "turnos",
                column: "tipo_atendimento_id");

            migrationBuilder.CreateIndex(
                name: "ux_turnos_medico_inicio",
                schema: "clinica",
                table: "turnos",
                columns: new[] { "medico_id", "inicio" },
                unique: true,
                filter: "status <> 'Cancelado'");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "turnos",
                schema: "clinica");
        }
    }
}
