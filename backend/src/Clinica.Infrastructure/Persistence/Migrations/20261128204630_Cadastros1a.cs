using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Clinica.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class Cadastros1a : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "medicos",
                schema: "clinica",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    usuario_id = table.Column<Guid>(type: "uuid", nullable: false),
                    nome = table.Column<string>(type: "character varying(150)", maxLength: 150, nullable: false),
                    especialidade = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    registro_profissional = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    ativo = table.Column<bool>(type: "boolean", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_medicos", x => x.id);
                    table.ForeignKey(
                        name: "FK_medicos_usuarios_usuario_id",
                        column: x => x.usuario_id,
                        principalSchema: "identidade",
                        principalTable: "usuarios",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "tipos_atendimento",
                schema: "clinica",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    nome = table.Column<string>(type: "character varying(80)", maxLength: 80, nullable: false),
                    tarifa_vigente = table.Column<decimal>(type: "numeric(10,2)", precision: 10, scale: 2, nullable: false),
                    ativo = table.Column<bool>(type: "boolean", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_tipos_atendimento", x => x.id);
                    table.CheckConstraint("ck_tipos_atendimento_tarifa", "tarifa_vigente >= 0");
                });

            migrationBuilder.CreateTable(
                name: "agendas_medico",
                schema: "clinica",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    medico_id = table.Column<Guid>(type: "uuid", nullable: false),
                    dia_semana = table.Column<short>(type: "smallint", nullable: false),
                    hora_inicio = table.Column<TimeOnly>(type: "time without time zone", nullable: false),
                    hora_fim = table.Column<TimeOnly>(type: "time without time zone", nullable: false),
                    duracao_turno_min = table.Column<short>(type: "smallint", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_agendas_medico", x => x.id);
                    table.CheckConstraint("ck_agendas_medico_dia", "dia_semana between 0 and 6");
                    table.CheckConstraint("ck_agendas_medico_duracao", "duracao_turno_min between 5 and 240");
                    table.CheckConstraint("ck_agendas_medico_fim", "hora_fim > hora_inicio");
                    table.ForeignKey(
                        name: "FK_agendas_medico_medicos_medico_id",
                        column: x => x.medico_id,
                        principalSchema: "clinica",
                        principalTable: "medicos",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_agendas_medico_medico_id_dia_semana",
                schema: "clinica",
                table: "agendas_medico",
                columns: new[] { "medico_id", "dia_semana" });

            migrationBuilder.CreateIndex(
                name: "IX_medicos_registro_profissional",
                schema: "clinica",
                table: "medicos",
                column: "registro_profissional",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_medicos_usuario_id",
                schema: "clinica",
                table: "medicos",
                column: "usuario_id",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_tipos_atendimento_nome",
                schema: "clinica",
                table: "tipos_atendimento",
                column: "nome",
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "agendas_medico",
                schema: "clinica");

            migrationBuilder.DropTable(
                name: "tipos_atendimento",
                schema: "clinica");

            migrationBuilder.DropTable(
                name: "medicos",
                schema: "clinica");
        }
    }
}
