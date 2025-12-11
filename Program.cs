using System;
using System.IO;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using FaceBridge;            // HikClient, NativeLoader
using FaceBridge.Models;     // (aunque ahora ya no usamos los DTO aquí directamente)
using System.Text;
using System.Text.Json;
var builder = WebApplication.CreateBuilder(args);

// Config
builder.Configuration.AddJsonFile("appsettings.json", optional: false, reloadOnChange: true);

// DI
builder.Services.AddSingleton<HikClient>();

var app = builder.Build();

// DLL nativas (HCNetSDK)
NativeLoader.Setup();

// Instancia de HikClient
var hik = app.Services.GetRequiredService<HikClient>();

try
{
    hik.InitAndLogin();
}
catch (Exception ex)
{
    Console.WriteLine("ERROR Init/Login: " + ex.Message);
    throw;
}

app.MapGet("/", () => "FaceBridge OK");
app.MapGet("/health", () => Results.Ok(new { ok = true }));

// =============== ROSTRO (igual que ya tenías) ===============
app.MapPost("/set-face", async (HttpContext ctx) =>
{
    try
    {
        var form = await ctx.Request.ReadFormAsync();
        string cardNo = form["cardNo"];
        int readerNo  = int.TryParse(form["readerNo"], out var rn) ? rn : 1;
        var file      = form.Files["faceFile"];

        if (file is null)
            return Results.Json(new { ok = false, err = (uint)1, msg = "faceFile missing" });

        using var ms = new MemoryStream();
        await file.CopyToAsync(ms);
        var jpg = ms.ToArray();

        if (jpg.Length == 0 || jpg.Length > 200 * 1024)
            return Results.Json(new { ok = false, err = (uint)2, msg = "Face JPG must be >0 and <=200KB" });

        bool ok  = hik.SetFace(cardNo, readerNo, jpg);
        uint err = ok ? 0u : hik.LastError();

        // Si la operación fue exitosa, notificar al Laravel (opcional)
        try
        {
            var notifyUrl = builder.Configuration["Notify:Url"];
            var notifySecret = builder.Configuration["Notify:Secret"];
            if (!string.IsNullOrWhiteSpace(notifyUrl) && ok)
            {
                using var http = new System.Net.Http.HttpClient();
                var payload = new { cardNo = cardNo, type = "face", readerNo = readerNo };
                var bytes = System.Text.Json.JsonSerializer.SerializeToUtf8Bytes(payload);
                var req = new System.Net.Http.HttpRequestMessage(System.Net.Http.HttpMethod.Post, notifyUrl);
                req.Content = new System.Net.Http.ByteArrayContent(bytes);
                req.Content.Headers.ContentType = new System.Net.Http.Headers.MediaTypeHeaderValue("application/json");
                if (!string.IsNullOrEmpty(notifySecret)) req.Headers.Add("X-HIK-NOTIFY", notifySecret);
                // fire-and-forget but await to catch network errors
                await http.SendAsync(req);
            }
        }
        catch (Exception ex)
        {
            Console.WriteLine("Notify error: " + ex.Message);
        }

        return Results.Json(new { ok, err });
    }
    catch (Exception ex)
    {
        Console.WriteLine("ERROR /set-face: " + ex);
        return Results.Json(new { ok = false, err = (uint)999, msg = ex.Message });
    }
});

// =============== /set-finger (multipart con plantilla) ===============
app.MapPost("/set-finger", async (HttpContext ctx) =>
{
    var form = await ctx.Request.ReadFormAsync();
    string cardNo = form["cardNo"]!;
    int readerNo  = int.TryParse(form["readerNo"], out var rn) ? rn : 1;
    int fingerId  = int.TryParse(form["fingerId"], out var fid) ? fid : 1;
    var file      = form.Files["fingerFile"];
    if (file is null) return Results.BadRequest("fingerFile missing");

    using var ms = new MemoryStream();
    await file.CopyToAsync(ms);
    var data = ms.ToArray();
    if (data.Length == 0 || data.Length > 10 * 1024)
        return Results.BadRequest("finger template must be >0 and <=10KB");

    bool ok;
    uint err;
    try
    {
        ok  = hik.SetFinger(cardNo, readerNo, fingerId, data);
        err = hik.LastError();

        // Notificar a Laravel si corresponde
        try
        {
            var notifyUrl = builder.Configuration["Notify:Url"];
            var notifySecret = builder.Configuration["Notify:Secret"];
            if (!string.IsNullOrWhiteSpace(notifyUrl) && ok)
            {
                using var http = new System.Net.Http.HttpClient();
                var payload = new { cardNo = cardNo, type = "finger", readerNo = readerNo, fingerId = fingerId };
                var bytes = System.Text.Json.JsonSerializer.SerializeToUtf8Bytes(payload);
                var req = new System.Net.Http.HttpRequestMessage(System.Net.Http.HttpMethod.Post, notifyUrl);
                req.Content = new System.Net.Http.ByteArrayContent(bytes);
                req.Content.Headers.ContentType = new System.Net.Http.Headers.MediaTypeHeaderValue("application/json");
                if (!string.IsNullOrEmpty(notifySecret)) req.Headers.Add("X-HIK-NOTIFY", notifySecret);
                await http.SendAsync(req);
            }
        }
        catch (Exception ex)
        {
            Console.WriteLine("Notify error: " + ex.Message);
        }

    }
    catch (Exception ex)
    {
        return Results.Json(new { ok = false, err = (uint)1, msg = ex.Message });
    }

    return Results.Json(new { ok, err });
});

// ============================================================
// =============== HUELLAS – FLUJO EN DOS PASOS ===============
// 1) /finger/capture  -> captura plantilla y la devuelve (Base64)
// 2) /finger/set      -> graba la plantilla devuelta al usuario
// ============================================================

// 1) CAPTURAR: acepta JSON **o** form-data/x-www-form-urlencoded
// 1) CAPTURAR: { "readerNo": 1 }  ->  { ok, err, templateBase64 }
app.MapPost("/finger/capture", async (HttpContext ctx) =>
{
    try
    {
        // Intentamos bindear el JSON al DTO FingerCaptureReq
        var body = await ctx.Request.ReadFromJsonAsync<FingerCaptureReq>();

        // Si viene null o sin readerNo, usamos 1 por defecto
        int readerNo = body?.readerNo > 0 ? body.readerNo : 1;

        var (ok, err, template) = hik.CaptureFingerprintTemplate(readerNo);

        if (!ok || template == null || template.Length == 0)
        {
            return Results.Json(new
            {
                ok  = false,
                err = err,
                msg = "No se obtuvo plantilla desde el dispositivo."
            });
        }

        var templateBase64 = Convert.ToBase64String(template);

        return Results.Json(new
        {
            ok  = true,
            err = 0u,
            templateBase64,
            msg = ""
        });
    }
    catch (Exception ex)
    {
        return Results.Json(new
        {
            ok  = false,
            err = 500u,
            msg = ex.Message
        });
    }
})
.WithName("HTTP: POST /finger/capture");
// 2) SET: { "cardNo": "...", "readerNo": 1, "fingerId": 1, "templateBase64": "..." }
app.MapPost("/finger/set", async ([FromBody] FingerSetReq req) =>
{
    try
    {
        var tpl = Convert.FromBase64String(req.templateBase64);

        if (tpl.Length == 0)
        {
            return Results.Json(new
            {
                ok  = false,
                err = 0u,
                msg = "Plantilla vacía"
            });
        }

        // Usamos tu método de alto nivel
        var (ok, err) = hik.SetFingerFromTemplate(req.cardNo, req.readerNo, req.fingerId, tpl);

        // Notificar a Laravel si se guardó correctamente
        try
        {
            var notifyUrl = builder.Configuration["Notify:Url"];
            var notifySecret = builder.Configuration["Notify:Secret"];
            if (!string.IsNullOrWhiteSpace(notifyUrl) && ok)
            {
                using var http = new System.Net.Http.HttpClient();
                var payload = new { cardNo = req.cardNo, type = "finger", readerNo = req.readerNo, fingerId = req.fingerId };
                var bytes = System.Text.Json.JsonSerializer.SerializeToUtf8Bytes(payload);
                var reqmsg = new System.Net.Http.HttpRequestMessage(System.Net.Http.HttpMethod.Post, notifyUrl);
                reqmsg.Content = new System.Net.Http.ByteArrayContent(bytes);
                reqmsg.Content.Headers.ContentType = new System.Net.Http.Headers.MediaTypeHeaderValue("application/json");
                if (!string.IsNullOrEmpty(notifySecret)) reqmsg.Headers.Add("X-HIK-NOTIFY", notifySecret);
                await http.SendAsync(reqmsg);
            }
        }
        catch (Exception ex)
        {
            Console.WriteLine("Notify error: " + ex.Message);
        }

        string msg = (!ok && err == 17)
            ? "NET_DVR_PARAMETER_ERROR (revisa: cardNo debe existir en el equipo, fingerId 0–9, readerNo correcto)"
            : "";

        return Results.Json(new { ok, err, msg });
    }
    catch (FormatException)
    {
        return Results.Json(new
        {
            ok  = false,
            err = 0u,
            msg = "templateBase64 inválido (no es Base64 válido)"
        });
    }
    catch (Exception ex)
    {
        return Results.Json(new
        {
            ok  = false,
            err = 500u,
            msg = ex.Message
        });
    }
})
.WithName("HTTP: POST /finger/set");


// Endpoint antiguo solo para mensaje
app.MapPost("/capture-finger", () =>
{
    return Results.Json(new
    {
        ok  = false,
        err = 0u,
        msg = "Usa el nuevo flujo en 2 pasos: POST /finger/capture y luego POST /finger/set"
    });
});
// Endpoint “legacy”: captura EN EL DISPOSITIVO y guarda directo
app.MapPost("/capture-finger-legacy", async (HttpContext ctx) =>
{
    // Soporta JSON o form-data
    string cardNo = "";
    int readerNo = 1;
    int fingerId = 1;

    if (ctx.Request.HasJsonContentType())
    {
        var body = await ctx.Request.ReadFromJsonAsync<Dictionary<string, string>>();
        if (body != null)
        {
            cardNo   = body.TryGetValue("cardNo", out var c) ? c : "";
            readerNo = body.TryGetValue("readerNo", out var r) && int.TryParse(r, out var rn) ? rn : 1;
            fingerId = body.TryGetValue("fingerId", out var f) && int.TryParse(f, out var fid) ? fid : 1;
        }
    }
    else
    {
        var form = await ctx.Request.ReadFormAsync();
        cardNo   = form["cardNo"];
        readerNo = int.TryParse(form["readerNo"], out var rn) ? rn : 1;
        fingerId = int.TryParse(form["fingerId"], out var fid) ? fid : 1;
    }

    bool ok;
    uint err;
    string msg = "";

    try
    {
        // ⚠️ Usa tu método antiguo de un solo paso
        ok  = hik.CaptureAndSetFinger(cardNo, readerNo, fingerId);
        err = hik.LastError();
    }
    catch (Exception ex)
    {
        ok  = false;
        err = 0;
        msg = ex.Message;
    }

    return Results.Json(new { ok, err, msg });
});

// Endpoint: borrar credenciales por EmployeeNo (acepta optional array "types": ["card","face","finger"]) 
app.MapPost("/delete-by-employee", async (HttpContext ctx) =>
{
    try
    {
        var body = await ctx.Request.ReadFromJsonAsync<System.Text.Json.JsonElement>();
        if (!body.TryGetProperty("employeeNo", out var empElem) || empElem.ValueKind != System.Text.Json.JsonValueKind.String)
            return Results.BadRequest(new { ok = false, err = 400, msg = "employeeNo required (string)" });

        string employeeNo = empElem.GetString() ?? "";

        // parse types if present
        var types = new System.Collections.Generic.List<string>();
        if (body.TryGetProperty("types", out var typesElem) && typesElem.ValueKind == System.Text.Json.JsonValueKind.Array)
        {
            foreach (var it in typesElem.EnumerateArray())
            {
                if (it.ValueKind == System.Text.Json.JsonValueKind.String)
                {
                    types.Add(it.GetString()!.ToLowerInvariant());
                }
            }
        }
        // if no types provided, assume all
        if (types.Count == 0) types.AddRange(new[] { "card", "face", "finger" });

        // Device settings from appsettings
        var ip = builder.Configuration["Hik:Ip"] ?? "192.168.22.21";
        var portStr = builder.Configuration["Hik:Port"] ?? "80";
        int port = int.TryParse(portStr, out var p) ? p : 80;
        var user = builder.Configuration["Hik:User"] ?? "admin";
        var pass = builder.Configuration["Hik:Pass"] ?? "Eureca2025";

        string deviceHost = ip.Contains(":") ? ip : ip + ":" + port;

        var handler = new System.Net.Http.HttpClientHandler() { Credentials = new System.Net.NetworkCredential(user, pass), PreAuthenticate = true };
        using var http = new System.Net.Http.HttpClient(handler) { Timeout = System.TimeSpan.FromSeconds(10) };

        var results = new System.Collections.Generic.Dictionary<string, object?>();

        if (types.Contains("card"))
        {
            try
            {
                var delCard = new System.Net.Http.HttpRequestMessage(System.Net.Http.HttpMethod.Delete, $"http://{deviceHost}/ISAPI/AccessControl/CardInfo/Delete?employeeNo={System.Net.WebUtility.UrlEncode(employeeNo)}");
                var r1 = await http.SendAsync(delCard);
                results["card"] = new { status = (int)r1.StatusCode, ok = r1.IsSuccessStatusCode, body = await r1.Content.ReadAsStringAsync() };
            }
            catch (Exception ex)
            {
                results["card"] = new { ok = false, err = ex.Message };
            }
        }

        if (types.Contains("face"))
{
    bool ok = false;
    try
    {
        var readerNoStr = builder.Configuration["Hik:ReaderNo"] ?? "1";
        int readerNo = int.TryParse(readerNoStr, out var r) ? r : 1;

        ok = hik.DeleteFace(employeeNo, readerNo);

        results["face"] = new
        {
            ok,
            err = ok ? 0 : hik.LastError()
        };
    }
    catch (Exception ex)
    {
        results["face"] = new { ok = false, err = ex.Message };
    }
}


        if (types.Contains("finger") || types.Contains("fp"))
{
    try
    {
        // Reader desde appsettings (Hik:ReaderNo), por defecto 1
        var readerNoStr = builder.Configuration["Hik:ReaderNo"] ?? "1";
        int readerNo = int.TryParse(readerNoStr, out var r) ? r : 1;

        // JSON que pide Hikvision para borrar por employeeNo
        var payload = new
        {
            FingerPrintDelete = new
            {
                mode = "byEmployeeNo",
                EmployeeNoDetail = new
                {
                    employeeNo = employeeNo,
                    enableCardReader = new[] { readerNo }
                }
            }
        };

        var json = JsonSerializer.Serialize(payload);

        var reqFp = new System.Net.Http.HttpRequestMessage(
            System.Net.Http.HttpMethod.Put,
            $"http://{deviceHost}/ISAPI/AccessControl/FingerPrint/Delete?format=json"
        );
        reqFp.Content = new StringContent(json, Encoding.UTF8, "application/json");

        var r3 = await http.SendAsync(reqFp);
        var fpBody = await r3.Content.ReadAsStringAsync();   // 👈 nombre distinto

        results["finger"] = new
        {
            status = (int)r3.StatusCode,
            ok = r3.IsSuccessStatusCode,
            body = fpBody
        };
    }
    catch (Exception ex)
    {
        results["finger"] = new { ok = false, err = ex.Message };
    }
}


        // Notificar a Laravel
        try
        {
            var notifyUrl = builder.Configuration["Notify:Url"];
            var notifySecret = builder.Configuration["Notify:Secret"];
            if (!string.IsNullOrWhiteSpace(notifyUrl))
            {
                using var http2 = new System.Net.Http.HttpClient();
                var payload = new { employeeNo = employeeNo, types = types, results };
                var bytes = System.Text.Json.JsonSerializer.SerializeToUtf8Bytes(payload);
                var req = new System.Net.Http.HttpRequestMessage(System.Net.Http.HttpMethod.Post, notifyUrl);
                req.Content = new System.Net.Http.ByteArrayContent(bytes);
                req.Content.Headers.ContentType = new System.Net.Http.Headers.MediaTypeHeaderValue("application/json");
                if (!string.IsNullOrEmpty(notifySecret)) req.Headers.Add("X-HIK-NOTIFY", notifySecret);
                await http2.SendAsync(req);
            }
        }
        catch (Exception ex)
        {
            Console.WriteLine("Notify error (delete): " + ex.Message);
        }

        return Results.Json(new { ok = true, msg = "attempted delete", results, types });
    }
    catch (Exception ex)
    {
        return Results.Json(new { ok = false, err = 500, msg = ex.Message });
    }
});

app.Run();
