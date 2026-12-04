using System.Net;
using Vertigo.Server.CrossCutting.Email.Models;

namespace Vertigo.Server.CrossCutting.Email.Templates;

internal static class EmailLayout
{
    internal const string Brand = "Vértigo The Game";

    internal static string Render((string Language, string Label, string Title) header, string body)
    {
        return $"""
            <!doctype html>
            <html lang="{header.Language}"><head><meta charset="utf-8">
            <meta name="viewport" content="width=device-width, initial-scale=1">
            <title>{WebUtility.HtmlEncode(header.Title)}</title></head>
            <body style="margin:0;background:#EEF3F8;color:#152D48;font-family:Arial,Helvetica,sans-serif">
            <table role="presentation" width="100%" style="border-collapse:collapse;background:#EEF3F8">
            <tr><td align="center" style="padding:16px 12px">
            <table role="presentation" width="100%" style="max-width:580px;border-collapse:collapse;background:#FFFFFF">
            <tr><td align="center" style="padding:20px 16px;background:#102743;color:#FFFFFF">
            <img src="cid:{EmailContent.BrandIllustrationContentId}" alt="" width="210" height="107"
                style="display:block;width:100%;max-width:210px;height:auto;margin:0 auto 12px;border:0">
            <p style="margin:0;font-size:22px;line-height:28px"><strong>{WebUtility.HtmlEncode(Brand)}</strong></p>
            </td></tr>
            <tr><td style="padding:24px 20px;font-size:16px;line-height:24px">
            <p style="margin:0 0 8px;color:#24784B;font-size:14px;line-height:20px"><strong>{WebUtility.HtmlEncode(
                header.Label)}</strong></p>
            <h1 style="margin:0 0 12px;color:#102743;font-size:24px;line-height:30px">{WebUtility.HtmlEncode(
                header.Title)}</h1>
            {body}
            </td></tr>
            <tr><td style="padding:12px 20px;background:#EAF2FC;color:#152D48;font-size:13px;line-height:19px">
            {WebUtility.HtmlEncode(Brand)}
            </td></tr></table></td></tr></table></body></html>
            """;
    }

    internal static string Description(string description)
    {
        return $"""<p style="margin:0">{WebUtility.HtmlEncode(description)}</p>""";
    }

    internal static string Verification((string Label, string Code, string? Duration) proof, string warning)
    {
        string duration = proof.Duration is null ? string.Empty
            : $"""<p style="margin:12px 0 0;color:#152D48">{WebUtility.HtmlEncode(proof.Duration)}</p>""";
        return $"""
            <table role="presentation" width="100%" style="margin:18px 0 0;border-collapse:collapse;background:#EAF2FC">
            <tr><td align="center" style="padding:14px 10px;color:#102743;border:1px solid #C4D4E3">
            <p style="margin:0;font-size:14px;line-height:20px">{WebUtility.HtmlEncode(proof.Label)}</p>
            <p style="margin:4px 0 0;font-size:36px;line-height:42px"><strong>{WebUtility.HtmlEncode(
                proof.Code)}</strong></p>
            </td></tr></table>
            {duration}
            <p style="margin:14px 0 0;padding:10px 12px;border-left:3px solid #38A169;background:#E9F7EF;color:#152D48">
            {WebUtility.HtmlEncode(warning)}</p>
            """;
    }

    internal static string SignOff(string signOff, string team)
    {
        return $"""
            <p style="margin:22px 0 0">{WebUtility.HtmlEncode(signOff)}<br>
            <strong>{WebUtility.HtmlEncode(team)}</strong></p>
            """;
    }
}
