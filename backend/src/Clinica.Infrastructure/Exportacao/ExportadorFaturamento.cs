using System.Globalization;
using System.Text;
using Clinica.Application.Relatorios;
using ClosedXML.Excel;

namespace Clinica.Infrastructure.Exportacao;

/// <summary>Exporta o relatório de faturamento em CSV e <c>.xlsx</c> a partir do DTO da tela (CMP-10, DT-29).</summary>
public sealed class ExportadorFaturamento : IExportadorFaturamento
{
    private static readonly CultureInfo PtBr = CultureInfo.GetCultureInfo("pt-BR");

    private static readonly string[] Cabecalho = ["Período", "Cobrado", "Estornos", "Faturamento", "Cobranças", "Atendimentos", "Pacientes atendidos"];

    /// <inheritdoc />
    public byte[] Csv(RelatorioFaturamentoDto r)
    {
        var sb = new StringBuilder().AppendJoin(';', Cabecalho).Append("\r\n");
        foreach (var l in r.Linhas)
        {
            Linha(sb, l.Periodo.ToString("dd/MM/yyyy", PtBr), l.Cobrado, l.Estornos, l.Faturamento, l.QuantidadeCobrancas, l.Atendimentos, l.PacientesAtendidos);
        }

        var t = r.Totais;
        Linha(sb, "Total", t.Cobrado, t.Estornos, t.Faturamento, t.QuantidadeCobrancas, t.Atendimentos, t.PacientesAtendidos);
        return [.. Encoding.UTF8.GetPreamble(), .. Encoding.UTF8.GetBytes(sb.ToString())];
    }

    private static void Linha(StringBuilder sb, string periodo, decimal cobrado, decimal estornos, decimal faturamento, int cobrancas, int atendimentos, int pacientes) =>
        sb.Append(periodo).Append(';')
            .Append(cobrado.ToString("0.00", PtBr)).Append(';').Append(estornos.ToString("0.00", PtBr)).Append(';').Append(faturamento.ToString("0.00", PtBr)).Append(';')
            .Append(cobrancas.ToString(PtBr)).Append(';').Append(atendimentos.ToString(PtBr)).Append(';').Append(pacientes.ToString(PtBr)).Append("\r\n");

    /// <inheritdoc />
    public byte[] Xlsx(RelatorioFaturamentoDto r)
    {
        using var livro = new XLWorkbook();
        var planilha = livro.AddWorksheet("Faturamento");
        for (var i = 0; i < Cabecalho.Length; i++)
        {
            planilha.Cell(1, i + 1).SetValue(Cabecalho[i]).Style.Font.Bold = true;
        }

        var linha = 2;
        foreach (var l in r.Linhas)
        {
            Preencher(planilha, linha++, null, l.Periodo, l.Cobrado, l.Estornos, l.Faturamento, l.QuantidadeCobrancas, l.Atendimentos, l.PacientesAtendidos);
        }

        var t = r.Totais;
        Preencher(planilha, linha, "Total", null, t.Cobrado, t.Estornos, t.Faturamento, t.QuantidadeCobrancas, t.Atendimentos, t.PacientesAtendidos);
        planilha.Row(linha).Style.Font.Bold = true;
        planilha.Columns().AdjustToContents();
        using var ms = new MemoryStream();
        livro.SaveAs(ms);
        return ms.ToArray();
    }

    private static void Preencher(
        IXLWorksheet p, int linha, string? rotulo, DateOnly? periodo, decimal cobrado, decimal estornos, decimal faturamento, int cobrancas, int atendimentos, int pacientes)
    {
        if (periodo is { } d)
        {
            p.Cell(linha, 1).SetValue(d.ToDateTime(TimeOnly.MinValue)).Style.DateFormat.Format = "dd/MM/yyyy";
        }
        else
        {
            p.Cell(linha, 1).SetValue(rotulo);
        }

        decimal[] valores = [cobrado, estornos, faturamento];
        for (var i = 0; i < valores.Length; i++)
        {
            p.Cell(linha, i + 2).SetValue(valores[i]).Style.NumberFormat.Format = "#,##0.00";
        }

        p.Cell(linha, 5).SetValue(cobrancas);
        p.Cell(linha, 6).SetValue(atendimentos);
        p.Cell(linha, 7).SetValue(pacientes);
    }
}
