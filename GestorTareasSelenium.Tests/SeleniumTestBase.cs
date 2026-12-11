using System.Diagnostics;
using System.Net;
using System.Net.Sockets;
using System.Text;
using NUnit.Framework;
using OpenQA.Selenium;
using OpenQA.Selenium.Chrome;
using OpenQA.Selenium.Support.UI;

namespace GestorTareasSelenium.Tests;

public class SeleniumTestBase
{
    private Process? _appProcess;
    private string? _tempProfileDir;
    protected IWebDriver Driver { get; private set; } = null!;
    protected WebDriverWait Wait { get; private set; } = null!;
    protected string BaseUrl { get; private set; } = string.Empty;

    private static readonly object ReportLock = new();
    private static readonly List<TestReportEntry> ReportEntries = new();
    private static string _runFolder = string.Empty;
    private static string _screenshotsFolder = string.Empty;

    [OneTimeSetUp]
    public void OneTimeSetUpSuite()
    {
        var baseDir = AppContext.BaseDirectory;
        var timestamp = DateTime.Now.ToString("yyyyMMdd_HHmmss");
        _runFolder = Path.Combine(baseDir, "TestResults", timestamp);
        _screenshotsFolder = Path.Combine(_runFolder, "Screenshots");
        Directory.CreateDirectory(_screenshotsFolder);
    }

    [SetUp]
    public void SetUpTest()
    {
        var port = GetFreePort();
        BaseUrl = $"http://127.0.0.1:{port}";

        StartWebApplication(BaseUrl);

        _tempProfileDir = Path.Combine(Path.GetTempPath(), $"chrome_profile_{Guid.NewGuid():N}");
        Directory.CreateDirectory(_tempProfileDir);

        var options = new ChromeOptions();
        options.AddArgument($"--user-data-dir={_tempProfileDir}");
        options.AddArgument("--window-size=1366,900");
        options.AddArgument("--disable-gpu");
        options.AddArgument("--no-sandbox");
        options.AddArgument("--disable-dev-shm-usage");
        options.AddArgument("--remote-allow-origins=*");
        options.AddArgument("--disable-extensions");
        options.AddArgument("--disable-popup-blocking");
        options.AddArgument("--no-first-run");

        Driver = new ChromeDriver(options);
        Driver.Manage().Timeouts().ImplicitWait = TimeSpan.FromSeconds(2);
        Wait = new WebDriverWait(Driver, TimeSpan.FromSeconds(10));

        Driver.Navigate().GoToUrl(BaseUrl);
    }

    [TearDown]
    public void TearDownTest()
    {
        var outcome = TestContext.CurrentContext.Result.Outcome.Status;
        var testName = TestContext.CurrentContext.Test.Name;
        var errorMessage = TestContext.CurrentContext.Result.Message;
        string? screenshotPath = null;

        try
        {
            if (Driver != null)
            {
                var safeName = SanitizeFileName($"{testName}_{outcome}");
                var fullPath = Path.Combine(_screenshotsFolder, $"{safeName}_{DateTime.Now:HHmmssfff}.png");
                var screenshot = ((ITakesScreenshot)Driver).GetScreenshot();
                screenshot.SaveAsFile(fullPath);
                screenshotPath = fullPath;
                TestContext.AddTestAttachment(fullPath, $"Captura ({outcome}) - {testName}");
            }
        }
        catch
        {
        }

        try
        {
            Driver?.Quit();
            Driver?.Dispose();
        }
        catch
        {
        }

        if (!string.IsNullOrWhiteSpace(_tempProfileDir) && Directory.Exists(_tempProfileDir))
        {
            try
            {
                Directory.Delete(_tempProfileDir, recursive: true);
            }
            catch
            {
            }
            _tempProfileDir = null;
        }

        StopWebApplication();

        lock (ReportLock)
        {
            ReportEntries.Add(new TestReportEntry(
                testName,
                outcome.ToString(),
                errorMessage,
                screenshotPath,
                DateTime.Now
            ));
        }
    }

    [OneTimeTearDown]
    public void OneTimeTearDownSuite()
    {
        if (string.IsNullOrWhiteSpace(_runFolder))
        {
            return;
        }

        Directory.CreateDirectory(_runFolder);
        var reportPath = Path.Combine(_runFolder, "reporte-selenium.html");

        List<TestReportEntry> snapshot;
        lock (ReportLock)
        {
            snapshot = ReportEntries.ToList();
        }

        var passed = snapshot.Count(r => r.Status.Equals("Passed", StringComparison.OrdinalIgnoreCase));
        var failed = snapshot.Count - passed;

        var sb = new StringBuilder();
        sb.AppendLine("<!DOCTYPE html>");
        sb.AppendLine("<html lang=\"es\">");
        sb.AppendLine("<head>");
        sb.AppendLine("<meta charset=\"UTF-8\">");
        sb.AppendLine("<title>Reporte de Pruebas Selenium - Gestor de Tareas</title>");
        sb.AppendLine("<style>");
        sb.AppendLine("body{font-family:Arial,sans-serif;background:#f4f5f7;color:#222;margin:24px;}");
        sb.AppendLine(".card{background:#fff;padding:20px;border-radius:8px;box-shadow:0 2px 8px rgba(0,0,0,.08);max-width:1100px;margin:0 auto;}");
        sb.AppendLine("table{width:100%;border-collapse:collapse;margin-top:16px;}");
        sb.AppendLine("th,td{border:1px solid #e5e7eb;padding:10px;text-align:left;vertical-align:top;font-size:14px;}");
        sb.AppendLine("th{background:#f9fafb;}");
        sb.AppendLine(".passed{color:#15803d;font-weight:bold;}");
        sb.AppendLine(".failed{color:#dc2626;font-weight:bold;}");
        sb.AppendLine("img{max-width:260px;border:1px solid #d1d5db;border-radius:4px;}");
        sb.AppendLine("</style>");
        sb.AppendLine("</head>");
        sb.AppendLine("<body><div class=\"card\">");
        sb.AppendLine("<h1>Reporte de Ejecución Selenium WebDriver</h1>");
        sb.AppendLine($"<p><strong>Total:</strong> {snapshot.Count} | <strong>Pasaron:</strong> {passed} | <strong>Fallaron:</strong> {failed}</p>");
        sb.AppendLine("<table><thead><tr><th>Escenario</th><th>Estado</th><th>Detalle / Error</th><th>Captura</th></tr></thead><tbody>");

        foreach (var item in snapshot)
        {
            var cssClass = item.Status.Equals("Passed", StringComparison.OrdinalIgnoreCase) ? "passed" : "failed";
            var relativeImg = string.IsNullOrWhiteSpace(item.ScreenshotPath)
                ? ""
                : Path.GetRelativePath(_runFolder, item.ScreenshotPath).Replace("\\", "/");

            sb.AppendLine("<tr>");
            sb.AppendLine($"<td>{WebUtility.HtmlEncode(item.TestName)}</td>");
            sb.AppendLine($"<td class=\"{cssClass}\">{WebUtility.HtmlEncode(item.Status)}</td>");
            sb.AppendLine($"<td>{WebUtility.HtmlEncode(item.Message ?? "-")}</td>");
            if (!string.IsNullOrWhiteSpace(relativeImg))
            {
                sb.AppendLine($"<td><a href=\"{relativeImg}\" target=\"_blank\"><img src=\"{relativeImg}\" alt=\"Captura\"></a></td>");
            }
            else
            {
                sb.AppendLine("<td>-</td>");
            }
            sb.AppendLine("</tr>");
        }

        sb.AppendLine("</tbody></table></div></body></html>");
        File.WriteAllText(reportPath, sb.ToString(), Encoding.UTF8);
        TestContext.AddTestAttachment(reportPath, "Reporte HTML de Pruebas Selenium");
    }

    private void StartWebApplication(string url)
    {
        var webDllPath = FindWebApplicationDll();
        ProcessStartInfo psi;

        if (webDllPath is not null && File.Exists(webDllPath))
        {
            psi = new ProcessStartInfo
            {
                FileName = "dotnet",
                Arguments = $"\"{webDllPath}\" --urls \"{url}\"",
                WorkingDirectory = Path.GetDirectoryName(webDllPath)!,
                UseShellExecute = false,
                RedirectStandardOutput = true,
                RedirectStandardError = true,
                CreateNoWindow = true
            };
        }
        else
        {
            var webProjectPath = FindWebProjectFile();
            if (webProjectPath is null)
            {
                throw new FileNotFoundException("No se encontró GestorTareasWeb.dll ni GestorTareasWeb.csproj.");
            }

            psi = new ProcessStartInfo
            {
                FileName = "dotnet",
                Arguments = $"run --no-build --project \"{webProjectPath}\" --urls \"{url}\"",
                WorkingDirectory = Path.GetDirectoryName(webProjectPath)!,
                UseShellExecute = false,
                RedirectStandardOutput = true,
                RedirectStandardError = true,
                CreateNoWindow = true
            };
        }

        psi.Environment["ASPNETCORE_URLS"] = url;
        psi.Environment["DOTNET_ENVIRONMENT"] = "Development";

        _appProcess = Process.Start(psi) ?? throw new InvalidOperationException("No se pudo iniciar el proceso de GestorTareasWeb.");
        WaitForServerReady(url, _appProcess);
    }

    private void StopWebApplication()
    {
        try
        {
            if (_appProcess is { HasExited: false })
            {
                _appProcess.Kill(entireProcessTree: true);
                _appProcess.WaitForExit(5000);
            }
        }
        catch
        {
        }
        finally
        {
            _appProcess?.Dispose();
            _appProcess = null;
        }
    }

    private static void WaitForServerReady(string url, Process process)
    {
        using var client = new HttpClient { Timeout = TimeSpan.FromSeconds(2) };
        var deadline = DateTime.UtcNow.AddSeconds(20);

        while (DateTime.UtcNow < deadline)
        {
            if (process.HasExited)
            {
                var stdErr = process.StandardError.ReadToEnd();
                var stdOut = process.StandardOutput.ReadToEnd();
                throw new InvalidOperationException(
                    $"GestorTareasWeb terminó inesperadamente (código {process.ExitCode}).\nSTDERR: {stdErr}\nSTDOUT: {stdOut}");
            }

            try
            {
                var resp = client.GetAsync(url).GetAwaiter().GetResult();
                if ((int)resp.StatusCode < 500)
                {
                    return;
                }
            }
            catch
            {
            }

            Thread.Sleep(250);
        }

        throw new TimeoutException($"La aplicación web no respondió en {url} dentro del tiempo esperado.");
    }

    private static string? FindWebApplicationDll()
    {
        var baseDir = AppContext.BaseDirectory;
        var candidate1 = Path.GetFullPath(Path.Combine(baseDir, "..", "..", "..", "..", "GestorTareasWeb", "bin", "Debug", "net10.0", "GestorTareasWeb.dll"));
        if (File.Exists(candidate1)) return candidate1;

        var candidate2 = Path.GetFullPath(Path.Combine(baseDir, "..", "..", "..", "..", "GestorTareasWeb", "bin", "Debug", "net9.0", "GestorTareasWeb.dll"));
        if (File.Exists(candidate2)) return candidate2;

        var repoRoot = FindRepoRoot(baseDir);
        if (repoRoot is not null)
        {
            var found = Directory.GetFiles(Path.Combine(repoRoot, "GestorTareasWeb", "bin"), "GestorTareasWeb.dll", SearchOption.AllDirectories)
                .FirstOrDefault();
            if (found is not null) return found;
        }

        return null;
    }

    private static string? FindWebProjectFile()
    {
        var repoRoot = FindRepoRoot(AppContext.BaseDirectory);
        if (repoRoot is null) return null;

        var csproj = Path.Combine(repoRoot, "GestorTareasWeb", "GestorTareasWeb.csproj");
        return File.Exists(csproj) ? csproj : null;
    }

    private static string? FindRepoRoot(string startDir)
    {
        var dir = new DirectoryInfo(startDir);
        while (dir is not null)
        {
            if (Directory.Exists(Path.Combine(dir.FullName, "GestorTareasWeb")))
            {
                return dir.FullName;
            }
            dir = dir.Parent;
        }
        return null;
    }

    private static int GetFreePort()
    {
        using var listener = new TcpListener(IPAddress.Loopback, 0);
        listener.Start();
        var port = ((IPEndPoint)listener.LocalEndpoint).Port;
        listener.Stop();
        return port;
    }

    private static string SanitizeFileName(string name)
    {
        foreach (var c in Path.GetInvalidFileNameChars())
        {
            name = name.Replace(c, '_');
        }
        return name;
    }

    protected IWebElement FindVisible(By locator)
    {
        return Wait.Until(d =>
        {
            var el = d.FindElements(locator).FirstOrDefault(e => e.Displayed);
            return el;
        })!;
    }

    protected void LoginAsAdmin()
    {
        FindVisible(By.Id("btnIrLogin")).Click();
        FindVisible(By.Id("txtUsuario")).Clear();
        FindVisible(By.Id("txtUsuario")).SendKeys("admin");
        FindVisible(By.Id("txtPassword")).Clear();
        FindVisible(By.Id("txtPassword")).SendKeys("1234");
        FindVisible(By.Id("btnLogin")).Click();
        Wait.Until(d => d.FindElement(By.Id("seccionTareas")).Displayed);
    }

    protected void CrearTareaUi(string titulo, string? descripcion = null, string? prioridad = null)
    {
        var inputTitulo = FindVisible(By.Id("titulo"));
        inputTitulo.Clear();
        inputTitulo.SendKeys(titulo);

        if (descripcion is not null)
        {
            var inputDesc = FindVisible(By.Id("descripcion"));
            inputDesc.Clear();
            inputDesc.SendKeys(descripcion);
        }

        if (prioridad is not null)
        {
            var selectPrioridad = new SelectElement(FindVisible(By.Id("prioridad")));
            selectPrioridad.SelectByValue(prioridad);
        }

        FindVisible(By.Id("btnAgregarTarea")).Click();
    }

    private sealed record TestReportEntry(
        string TestName,
        string Status,
        string? Message,
        string? ScreenshotPath,
        DateTime ExecutedAt
    );
}