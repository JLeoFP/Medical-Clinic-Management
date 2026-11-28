using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Clinica.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class Pacientes : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "pacientes",
                schema: "clinica",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    nome = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    sobrenome = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    sexo = table.Column<string>(type: "character varying(10)", maxLength: 10, nullable: false),
                    data_nascimento = table.Column<DateOnly>(type: "date", nullable: false),
                    cpf = table.Column<string>(type: "char(11)", nullable: false),
                    email = table.Column<string>(type: "character varying(254)", maxLength: 254, nullable: false),
                    telefone = table.Column<string>(type: "character varying(11)", maxLength: 11, nullable: false),
                    telefone_familiar = table.Column<string>(type: "character varying(11)", maxLength: 11, nullable: true),
                    obra_social = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                    bairro = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    logradouro = table.Column<string>(type: "character varying(150)", maxLength: 150, nullable: false),
                    numero = table.Column<string>(type: "character varying(10)", maxLength: 10, nullable: false),
                    complemento = table.Column<string>(type: "character varying(60)", maxLength: 60, nullable: true),
                    usuario_id = table.Column<Guid>(type: "uuid", nullable: true),
                    origem_cadastro = table.Column<string>(type: "character varying(10)", maxLength: 10, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_pacientes", x => x.id);
                    table.CheckConstraint("ck_pacientes_origem_cadastro", "origem_cadastro in ('Recepcao','Portal')");
                    table.CheckConstraint("ck_pacientes_sexo", "sexo in ('Homem','Mulher')");
                    table.ForeignKey(
                        name: "FK_pacientes_usuarios_usuario_id",
                        column: x => x.usuario_id,
                        principalSchema: "identidade",
                        principalTable: "usuarios",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_pacientes_cpf",
                schema: "clinica",
                table: "pacientes",
                column: "cpf",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_pacientes_email",
                schema: "clinica",
                table: "pacientes",
                column: "email",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_pacientes_usuario_id",
                schema: "clinica",
                table: "pacientes",
                column: "usuario_id",
                unique: true);
            // Busca por prefixo de nome/sobrenome (RF-03, DT-49); expressão não é modelável no EF.
            migrationBuilder.Sql(
                "CREATE INDEX ix_pacientes_nome ON clinica.pacientes (lower(nome) varchar_pattern_ops, lower(sobrenome) varchar_pattern_ops);");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "pacientes",
                schema: "clinica");
        }
    }
}
