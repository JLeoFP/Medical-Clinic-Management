using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Clinica.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class Cobrancas : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "fechamentos_caixa",
                schema: "clinica",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    data = table.Column<DateOnly>(type: "date", nullable: false),
                    total_dinheiro = table.Column<decimal>(type: "numeric(12,2)", precision: 12, scale: 2, nullable: false),
                    total_credito = table.Column<decimal>(type: "numeric(12,2)", precision: 12, scale: 2, nullable: false),
                    total_debito = table.Column<decimal>(type: "numeric(12,2)", precision: 12, scale: 2, nullable: false),
                    total_descontos = table.Column<decimal>(type: "numeric(12,2)", precision: 12, scale: 2, nullable: false),
                    total_estornos = table.Column<decimal>(type: "numeric(12,2)", precision: 12, scale: 2, nullable: false),
                    total_geral = table.Column<decimal>(type: "numeric(12,2)", precision: 12, scale: 2, nullable: false),
                    quantidade_cobrancas = table.Column<int>(type: "integer", nullable: false),
                    funcionario_id = table.Column<Guid>(type: "uuid", nullable: false),
                    fechado_em = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_fechamentos_caixa", x => x.id);
                    table.ForeignKey(
                        name: "FK_fechamentos_caixa_usuarios_funcionario_id",
                        column: x => x.funcionario_id,
                        principalSchema: "identidade",
                        principalTable: "usuarios",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "cobrancas",
                schema: "clinica",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    turno_id = table.Column<Guid>(type: "uuid", nullable: false),
                    paciente_id = table.Column<Guid>(type: "uuid", nullable: false),
                    medico_id = table.Column<Guid>(type: "uuid", nullable: false),
                    tipo_atendimento_id = table.Column<Guid>(type: "uuid", nullable: false),
                    meio_pagamento = table.Column<string>(type: "character varying(10)", maxLength: 10, nullable: false),
                    valor_bruto = table.Column<decimal>(type: "numeric(10,2)", precision: 10, scale: 2, nullable: false),
                    percentual_desconto = table.Column<decimal>(type: "numeric(5,2)", precision: 5, scale: 2, nullable: false),
                    desconto = table.Column<decimal>(type: "numeric(10,2)", precision: 10, scale: 2, nullable: false),
                    valor_final = table.Column<decimal>(type: "numeric(10,2)", precision: 10, scale: 2, nullable: false),
                    registrada_em = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    funcionario_id = table.Column<Guid>(type: "uuid", nullable: false),
                    estornada = table.Column<bool>(type: "boolean", nullable: false),
                    estornada_em = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    estornada_por = table.Column<Guid>(type: "uuid", nullable: true),
                    justificativa_estorno = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                    fechamento_caixa_id = table.Column<Guid>(type: "uuid", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_cobrancas", x => x.id);
                    table.CheckConstraint("ck_cobrancas_estorno", "estornada = false or (justificativa_estorno is not null and estornada_em is not null and estornada_por is not null)");
                    table.CheckConstraint("ck_cobrancas_meio_pagamento", "meio_pagamento in ('Credito','Debito','Dinheiro')");
                    table.CheckConstraint("ck_cobrancas_valor_bruto", "valor_bruto >= 0");
                    table.CheckConstraint("ck_cobrancas_valor_final", "valor_final = valor_bruto - desconto");
                    table.ForeignKey(
                        name: "FK_cobrancas_fechamentos_caixa_fechamento_caixa_id",
                        column: x => x.fechamento_caixa_id,
                        principalSchema: "clinica",
                        principalTable: "fechamentos_caixa",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_cobrancas_medicos_medico_id",
                        column: x => x.medico_id,
                        principalSchema: "clinica",
                        principalTable: "medicos",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_cobrancas_pacientes_paciente_id",
                        column: x => x.paciente_id,
                        principalSchema: "clinica",
                        principalTable: "pacientes",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_cobrancas_tipos_atendimento_tipo_atendimento_id",
                        column: x => x.tipo_atendimento_id,
                        principalSchema: "clinica",
                        principalTable: "tipos_atendimento",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_cobrancas_turnos_turno_id",
                        column: x => x.turno_id,
                        principalSchema: "clinica",
                        principalTable: "turnos",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_cobrancas_usuarios_estornada_por",
                        column: x => x.estornada_por,
                        principalSchema: "identidade",
                        principalTable: "usuarios",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_cobrancas_usuarios_funcionario_id",
                        column: x => x.funcionario_id,
                        principalSchema: "identidade",
                        principalTable: "usuarios",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_cobrancas_estornada_em",
                schema: "clinica",
                table: "cobrancas",
                column: "estornada_em");

            migrationBuilder.CreateIndex(
                name: "IX_cobrancas_estornada_por",
                schema: "clinica",
                table: "cobrancas",
                column: "estornada_por");

            migrationBuilder.CreateIndex(
                name: "IX_cobrancas_fechamento_caixa_id",
                schema: "clinica",
                table: "cobrancas",
                column: "fechamento_caixa_id");

            migrationBuilder.CreateIndex(
                name: "IX_cobrancas_funcionario_id",
                schema: "clinica",
                table: "cobrancas",
                column: "funcionario_id");

            migrationBuilder.CreateIndex(
                name: "IX_cobrancas_medico_id_registrada_em",
                schema: "clinica",
                table: "cobrancas",
                columns: new[] { "medico_id", "registrada_em" });

            migrationBuilder.CreateIndex(
                name: "IX_cobrancas_paciente_id",
                schema: "clinica",
                table: "cobrancas",
                column: "paciente_id");

            migrationBuilder.CreateIndex(
                name: "IX_cobrancas_registrada_em",
                schema: "clinica",
                table: "cobrancas",
                column: "registrada_em");

            migrationBuilder.CreateIndex(
                name: "IX_cobrancas_tipo_atendimento_id_registrada_em",
                schema: "clinica",
                table: "cobrancas",
                columns: new[] { "tipo_atendimento_id", "registrada_em" });

            migrationBuilder.CreateIndex(
                name: "ux_cobrancas_turno_ativa",
                schema: "clinica",
                table: "cobrancas",
                column: "turno_id",
                unique: true,
                filter: "estornada = false");

            migrationBuilder.CreateIndex(
                name: "IX_fechamentos_caixa_funcionario_id",
                schema: "clinica",
                table: "fechamentos_caixa",
                column: "funcionario_id");

            migrationBuilder.CreateIndex(
                name: "ux_fechamentos_caixa_data",
                schema: "clinica",
                table: "fechamentos_caixa",
                column: "data",
                unique: true);

            // RN-11 / DT-15: o papel da aplicação nunca apaga registros financeiros.
            migrationBuilder.Sql("REVOKE DELETE, TRUNCATE ON clinica.cobrancas, clinica.fechamentos_caixa FROM clinica_app;");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "cobrancas",
                schema: "clinica");

            migrationBuilder.DropTable(
                name: "fechamentos_caixa",
                schema: "clinica");
        }
    }
}
