using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Text;
using System.Threading.Tasks;
using AngleSharp.Html.Parser;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace eShopLegacyMVC.Host.Tests.Storage;

internal static class DocumentTestClient
{
    private static readonly HtmlParser Parser = new();

    internal sealed record TestFile(string FieldName, string FileName, string ContentType, string Content);

    public static Task UploadDocumentsAsync(HttpClient client, params TestFile[] files) =>
        UploadDocumentsAsync(client, "/documents/upload", files);

    public static async Task UploadDocumentsAsync(HttpClient client, string path, params TestFile[] files)
    {
        var response = await PostUploadAsync(client, path, expectRedirect: true, files);
        Assert.AreEqual(HttpStatusCode.Redirect, response.StatusCode);
    }

    public static Task<HttpResponseMessage> PostUploadAsync(HttpClient client, bool expectRedirect, params TestFile[] files) =>
        PostUploadAsync(client, "/documents/upload", expectRedirect, files);

    public static async Task<HttpResponseMessage> PostUploadAsync(
        HttpClient client,
        string path,
        bool expectRedirect,
        params TestFile[] files)
    {
        var token = await AntiForgeryTokenExtractor.ExtractAsync(client, "/documents/upload");
        using var form = new MultipartFormDataContent();

        foreach (var file in files)
        {
            var stream = new MemoryStream(Encoding.UTF8.GetBytes(file.Content));
            var content = new StreamContent(stream);
            content.Headers.ContentType = new MediaTypeHeaderValue(file.ContentType);
            form.Add(content, file.FieldName, file.FileName);
        }

        form.Add(new StringContent(token), "__RequestVerificationToken");

        var response = await client.PostAsync(path, form);
        if (expectRedirect)
        {
            Assert.AreEqual(HttpStatusCode.Redirect, response.StatusCode);
        }

        return response;
    }

    public static IReadOnlyList<string> ExtractDocumentNames(string html)
    {
        var document = Parser.ParseDocument(html);
        return document.QuerySelectorAll("table tbody tr td:first-child")
            .Select(cell => cell.TextContent.Trim())
            .Where(name => !string.IsNullOrEmpty(name))
            .ToList();
    }
}
