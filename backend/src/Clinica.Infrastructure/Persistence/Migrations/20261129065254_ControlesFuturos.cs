using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Clinica.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class ControlesFuturos : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "controles_futuros",
                schema: "clinica",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    paciente_id = table.Column<Guid>(type: "uuid", nullable: false),
                    medico_id = table.Column<Guid>(type: "uuid", nullable: false),
                    evolucao_origem_id = table.Column<Guid>(type: "uuid", nullable: true),
                    prazo_quantidade = table.Column<short>(type: "smallint", nullable: true),
                    prazo_unidade = table.Column<string>(type: "character varying(10)", maxLength: 10, nullable: true),
                    data_prevista = table.Column<DateOnly>(type: "date", nullable: false),
                    status = table.Column<string>(type: "character varying(12)", maxLength: 12, nullable: false),
                    turno_id = table.Column<Guid>(type: "uuid", nullable: true),
                    motivo_cancelamento = table.Column<string>(type: "character varying(250)", maxLength: 250, nullable: true),
                    xmin = table.Column<uint>(type: "xid", rowVersion: true, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_controles_futuros", x => x.id);
                    table.CheckConstraint("ck_controles_futuros_prazo_unidade", "prazo_unidade in ('Semanas','Meses')");
                    table.CheckConstraint("ck_controles_futuros_status", "status in ('Pendente','NaJanela','Contatado','Agendado','Realizado','Cancelado')");
                    table.ForeignKey(
                        name: "FK_controles_futuros_evolucoes_evolucao_origem_id",
                        column: x => x.evolucao_origem_id,
                        principalSchema: "clinica",
                        principalTable: "evolucoes",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_controles_futuros_medicos_medico_id",
                        column: x => x.medico_id,
                        principalSchema: "clinica",
                        principalTable: "medicos",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_controles_futuros_pacientes_paciente_id",
                        column: x => x.paciente_id,
                        principalSchema: "clinica",
                        principalTable: "pacientes",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_controles_futuros_turnos_turno_id",
                        column: x => x.turno_id,
                        principalSchema: "clinica",
                        principalTable: "turnos",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "tentativas_contato",
                schema: "clinica",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    controle_id = table.Column<Guid>(type: "uuid", nullable: false),
                    funcionario_id = table.Column<Guid>(type: "uuid", nullable: false),
                    realizada_em = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    canal = table.Column<string>(type: "character varying(15)", maxLength: 15, nullable: false),
                    resultado = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    observacao = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_tentativas_contato", x => x.id);
                    table.CheckConstraint("ck_tentativas_contato_canal", "canal in ('Telefone','WhatsApp','Email','Presencial')");
                    table.CheckConstraint("ck_tentativas_contato_resultado", "resultado in ('Agendou','NaoAtendeu','RetornarDepois','NumeroInvalido','Recusou')");
                    table.ForeignKey(
                        name: "FK_tentativas_contato_controles_futuros_controle_id",
                        column: x => x.controle_id,
                        principalSchema: "clinica",
                        principalTable: "controles_futuros",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_tentativas_contato_usuarios_funcionario_id",
                        column: x => x.funcionario_id,
                        principalSchema: "identidade",
                        principalTable: "usuarios",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_controles_futuros_medico_id_status",
                schema: "clinica",
                table: "controles_futuros",
                columns: new[] { "medico_id", "status" });

            migrationBuilder.CreateIndex(
                name: "IX_controles_futuros_paciente_id",
                schema: "clinica",
                table: "controles_futuros",
                column: "paciente_id");

            migrationBuilder.CreateIndex(
                name: "IX_controles_futuros_status_data_prevista",
                schema: "clinica",
                table: "controles_futuros",
                columns: new[] { "status", "data_prevista" });

            migrationBuilder.CreateIndex(
                name: "ux_controles_futuros_evolucao",
                schema: "clinica",
                table: "controles_futuros",
                column: "evolucao_origem_id",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ux_controles_futuros_turno",
                schema: "clinica",
                table: "controles_futuros",
                column: "turno_id",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_tentativas_contato_controle_id_realizada_em",
                schema: "clinica",
                table: "tentativas_contato",
                columns: new[] { "controle_id", "realizada_em" });

            migrationBuilder.CreateIndex(
                name: "IX_tentativas_contato_funcionario_id",
                schema: "clinica",
                table: "tentativas_contato",
                column: "funcionario_id");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "tentativas_contato",
                schema: "clinica");

            migrationBuilder.DropTable(
                name: "controles_futuros",
                schema: "clinica");
        }
    }
}
