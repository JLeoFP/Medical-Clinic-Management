using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Clinica.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class Evolucoes : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "evolucoes",
                schema: "clinica",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    paciente_id = table.Column<Guid>(type: "uuid", nullable: false),
                    medico_id = table.Column<Guid>(type: "uuid", nullable: false),
                    turno_id = table.Column<Guid>(type: "uuid", nullable: true),
                    data_atendimento = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    motivo = table.Column<string>(type: "character varying(4000)", maxLength: 4000, nullable: false),
                    observacoes = table.Column<string>(type: "character varying(4000)", maxLength: 4000, nullable: true),
                    medicamentos = table.Column<string>(type: "character varying(4000)", maxLength: 4000, nullable: true),
                    indicacoes = table.Column<string>(type: "character varying(4000)", maxLength: 4000, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_evolucoes", x => x.id);
                    table.ForeignKey(
                        name: "FK_evolucoes_medicos_medico_id",
                        column: x => x.medico_id,
                        principalSchema: "clinica",
                        principalTable: "medicos",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_evolucoes_pacientes_paciente_id",
                        column: x => x.paciente_id,
                        principalSchema: "clinica",
                        principalTable: "pacientes",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_evolucoes_turnos_turno_id",
                        column: x => x.turno_id,
                        principalSchema: "clinica",
                        principalTable: "turnos",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_evolucoes_medico_id",
                schema: "clinica",
                table: "evolucoes",
                column: "medico_id");

            migrationBuilder.CreateIndex(
                name: "IX_evolucoes_paciente_id_data_atendimento",
                schema: "clinica",
                table: "evolucoes",
                columns: new[] { "paciente_id", "data_atendimento" });

            migrationBuilder.CreateIndex(
                name: "ux_evolucoes_turno",
                schema: "clinica",
                table: "evolucoes",
                column: "turno_id",
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "evolucoes",
                schema: "clinica");
        }
    }
}
