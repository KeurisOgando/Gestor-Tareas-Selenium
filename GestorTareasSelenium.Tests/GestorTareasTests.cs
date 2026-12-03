using NUnit.Framework;
using OpenQA.Selenium;

namespace GestorTareasSelenium.Tests;

[TestFixture]
public class GestorTareasTests : SeleniumTestBase
{
    private static bool TryGetCardText(IWebElement card, out string text)
    {
        try
        {
            text = card.Text;
            return true;
        }
        catch (StaleElementReferenceException)
        {
            text = string.Empty;
            return false;
        }
    }

    private string GetElementTextOrContent(IWebElement element)
    {
        try
        {
            var txt = element.Text;
            if (!string.IsNullOrWhiteSpace(txt))
            {
                return txt;
            }

            if (Driver is IJavaScriptExecutor js)
            {
                return js.ExecuteScript("return arguments[0].textContent || '';", element) as string ?? string.Empty;
            }
        }
        catch (StaleElementReferenceException)
        {
        }

        return string.Empty;
    }

    private IWebElement WaitForNonEmptyElement(By locator)
    {
        return Wait.Until(d =>
        {
            var elements = d.FindElements(locator);
            return elements.FirstOrDefault(e =>
            {
                try
                {
                    var txt = e.Text;
                    if (string.IsNullOrWhiteSpace(txt) && d is IJavaScriptExecutor js)
                    {
                        txt = js.ExecuteScript("return arguments[0].textContent || '';", e) as string;
                    }

                    return e.Displayed && !string.IsNullOrWhiteSpace(txt);
                }
                catch (StaleElementReferenceException)
                {
                    return false;
                }
            });
        })!;
    }

    private IWebElement WaitForCardWithText(params string[] expectedTexts)
    {
        return Wait.Until(d =>
        {
            var cards = d.FindElements(By.CssSelector(".tarea-card"));
            return cards.FirstOrDefault(c =>
            {
                if (!TryGetCardText(c, out var txt))
                {
                    return false;
                }

                return expectedTexts.All(t => txt.Contains(t, StringComparison.Ordinal));
            });
        })!;
    }

    // HU-01: Registro de usuario
    [Test, Order(1)]
    public void HU01_Escenario01_RegistroExitosoRedirigeALoginConUsuarioPrellenado()
    {
        var nuevoUsuario = $"user_{Guid.NewGuid().ToString("N")[..8]}";

        FindVisible(By.Id("btnIrRegistro")).Click();
        FindVisible(By.Id("txtNuevoUsuario")).SendKeys(nuevoUsuario);
        FindVisible(By.Id("txtNuevaPassword")).SendKeys("clave123");
        FindVisible(By.Id("txtConfirmarPassword")).SendKeys("clave123");
        FindVisible(By.Id("btnRegistrar")).Click();

        var mensaje = WaitForNonEmptyElement(By.Id("mensajeAuth"));
        Assert.That(GetElementTextOrContent(mensaje), Does.Contain("Usuario registrado correctamente"));

        var vistaLogin = FindVisible(By.Id("vistaLogin"));
        Assert.That(vistaLogin.Displayed, Is.True);
        Assert.That(Driver.FindElement(By.Id("txtUsuario")).GetAttribute("value"), Is.EqualTo(nuevoUsuario));
    }

    [Test, Order(2)]
    public void HU01_Escenario02_RegistroFallaCuandoContrasenasNoCoinciden()
    {
        FindVisible(By.Id("btnIrRegistro")).Click();
        FindVisible(By.Id("txtNuevoUsuario")).SendKeys("usuarioTest");
        FindVisible(By.Id("txtNuevaPassword")).SendKeys("clave123");
        FindVisible(By.Id("txtConfirmarPassword")).SendKeys("otraClave999");
        FindVisible(By.Id("btnRegistrar")).Click();

        var mensaje = WaitForNonEmptyElement(By.Id("mensajeAuth"));
        Assert.That(GetElementTextOrContent(mensaje), Does.Contain("Las contrasenas no coinciden"));
    }

    [Test, Order(3)]
    public void HU01_Escenario03_RegistroFallaConUsuarioDuplicado()
    {
        FindVisible(By.Id("btnIrRegistro")).Click();
        FindVisible(By.Id("txtNuevoUsuario")).SendKeys("admin");
        FindVisible(By.Id("txtNuevaPassword")).SendKeys("1234");
        FindVisible(By.Id("txtConfirmarPassword")).SendKeys("1234");
        FindVisible(By.Id("btnRegistrar")).Click();

        var mensaje = WaitForNonEmptyElement(By.Id("mensajeAuth"));
        Assert.That(GetElementTextOrContent(mensaje), Does.Contain("El nombre de usuario ya esta registrado"));
    }

    // HU-02: Inicio y cierre de sesión
    [Test, Order(4)]
    public void HU02_Escenario04_LoginExitosoConCredencialesValidasMuestraPanelTareas()
    {
        LoginAsAdmin();

        var lblUsuario = FindVisible(By.Id("lblUsuarioActivo"));
        Assert.That(lblUsuario.Text, Does.Contain("admin"));
        Assert.That(Driver.FindElement(By.Id("seccionTareas")).Displayed, Is.True);
    }

    [Test, Order(5)]
    public void HU02_Escenario05_LoginFallaConCredencialesInvalidas()
    {
        FindVisible(By.Id("btnIrLogin")).Click();
        FindVisible(By.Id("txtUsuario")).SendKeys("admin");
        FindVisible(By.Id("txtPassword")).SendKeys("passwordIncorrecta");
        FindVisible(By.Id("btnLogin")).Click();

        var mensaje = WaitForNonEmptyElement(By.Id("mensajeAuth"));
        Assert.That(GetElementTextOrContent(mensaje), Does.Contain("Credenciales invalidas"));
        Assert.That(Driver.FindElement(By.Id("seccionTareas")).Displayed, Is.False);
    }

    [Test, Order(6)]
    public void HU02_Escenario06_CerrarSesionRegresaAPantallaBienvenida()
    {
        LoginAsAdmin();
        FindVisible(By.Id("btnLogout")).Click();

        Wait.Until(d => d.FindElement(By.Id("vistaBienvenida")).Displayed);
        Assert.That(Driver.FindElement(By.Id("seccionTareas")).Displayed, Is.False);
        Assert.That(Driver.FindElement(By.Id("barraUsuario")).Displayed, Is.False);
    }

    // HU-03: Creación de tareas y validaciones
    [Test, Order(7)]
    public void HU03_Escenario07_CrearTareaValidaConTituloYDescripcion()
    {
        LoginAsAdmin();
        CrearTareaUi("Comprar suministros", "Comprar cuadernos y lapiceros");

        var card = WaitForCardWithText("Comprar suministros", "Comprar cuadernos y lapiceros");
        Assert.That(card.Text, Does.Contain("Comprar suministros"));
        Assert.That(card.Text, Does.Contain("Comprar cuadernos y lapiceros"));
    }

    [Test, Order(8)]
    public void HU03_Escenario08_CrearTareaFallaConTituloVacio()
    {
        LoginAsAdmin();
        CrearTareaUi("   ", "Descripción sin título");

        var mensaje = WaitForNonEmptyElement(By.Id("mensaje"));
        Assert.That(GetElementTextOrContent(mensaje), Does.Contain("El titulo es obligatorio"));
        Assert.That(Driver.FindElements(By.CssSelector(".tarea-card")).Count, Is.EqualTo(0));
    }

    [Test, Order(9)]
    public void HU03_Escenario09_CrearTareaFallaConTituloFueraDeRango()
    {
        LoginAsAdmin();
        CrearTareaUi("Ab", "Título demasiado corto");

        var mensaje = WaitForNonEmptyElement(By.Id("mensaje"));
        Assert.That(GetElementTextOrContent(mensaje), Does.Contain("El titulo debe tener entre 3 y 60 caracteres"));
        Assert.That(Driver.FindElements(By.CssSelector(".tarea-card")).Count, Is.EqualTo(0));
    }

    // HU-04: Listado, filtros y estado completada
    [Test, Order(10)]
    public void HU04_Escenario10_MarcarTareaComoCompletadaYDesmarcarPendiente()
    {
        LoginAsAdmin();
        CrearTareaUi("Preparar presentación", "Revisar diapositivas");
        Wait.Until(d => d.FindElements(By.CssSelector(".tarea-card")).Count == 1);

        var card = FindVisible(By.CssSelector(".tarea-card"));
        card.FindElement(By.XPath(".//button[normalize-space()='Completar']")).Click();

        Wait.Until(d =>
        {
            try
            {
                var titulo = d.FindElement(By.CssSelector(".tarea-card .tarea-titulo"));
                return titulo.Text.Contains("(Completada)") && (titulo.GetAttribute("class") ?? "").Contains("completada");
            }
            catch (StaleElementReferenceException)
            {
                return false;
            }
        });

        FindVisible(By.CssSelector(".tarea-card")).FindElement(By.XPath(".//button[normalize-space()='Marcar pendiente']")).Click();

        Wait.Until(d =>
        {
            try
            {
                var titulo = d.FindElement(By.CssSelector(".tarea-card .tarea-titulo"));
                return !titulo.Text.Contains("(Completada)");
            }
            catch (StaleElementReferenceException)
            {
                return false;
            }
        });
    }

    [Test, Order(11)]
    public void HU04_Escenario11_FiltrarTareasPorPendientesYCompletadas()
    {
        LoginAsAdmin();
        CrearTareaUi("Tarea pendiente uno", "Pendiente");
        Wait.Until(d => d.FindElements(By.CssSelector(".tarea-card")).Count == 1);

        CrearTareaUi("Tarea para completar", "Completada");
        Wait.Until(d => d.FindElements(By.CssSelector(".tarea-card")).Count == 2);

        var segundaCard = Driver.FindElements(By.CssSelector(".tarea-card"))[1];
        segundaCard.FindElement(By.XPath(".//button[normalize-space()='Completar']")).Click();
        Wait.Until(d => d.FindElements(By.CssSelector(".tarea-titulo.completada")).Count == 1);

        FindVisible(By.Id("filtroPendientes")).Click();
        Wait.Until(d => d.FindElements(By.CssSelector(".tarea-card")).Count == 1);
        Assert.That(FindVisible(By.CssSelector(".tarea-card")).Text, Does.Contain("Tarea pendiente uno"));

        FindVisible(By.Id("filtroCompletadas")).Click();
        Wait.Until(d => d.FindElements(By.CssSelector(".tarea-card")).Count == 1);
        Assert.That(FindVisible(By.CssSelector(".tarea-card")).Text, Does.Contain("Tarea para completar"));
    }

    [Test, Order(12)]
    public void HU04_Escenario12_FiltroTodasMuestraTodasLasTareas()
    {
        LoginAsAdmin();
        CrearTareaUi("Primera tarea", "Uno");
        Wait.Until(d => d.FindElements(By.CssSelector(".tarea-card")).Count == 1);
        CrearTareaUi("Segunda tarea", "Dos");
        Wait.Until(d => d.FindElements(By.CssSelector(".tarea-card")).Count == 2);

        FindVisible(By.Id("filtroCompletadas")).Click();
        Wait.Until(d => d.FindElements(By.CssSelector(".tarea-card")).Count == 0);

        FindVisible(By.Id("filtroTodas")).Click();
        Wait.Until(d => d.FindElements(By.CssSelector(".tarea-card")).Count == 2);
    }

    // HU-05: Edición y eliminación de tareas
    [Test, Order(13)]
    public void HU05_Escenario13_EditarTituloYDescripcionDeTareaExistente()
    {
        LoginAsAdmin();
        CrearTareaUi("Título inicial", "Descripción inicial");
        Wait.Until(d => d.FindElements(By.CssSelector(".tarea-card")).Count == 1);

        var card = FindVisible(By.CssSelector(".tarea-card"));
        card.FindElement(By.CssSelector(".btn-editar")).Click();

        var inputTitulo = FindVisible(By.CssSelector(".input-editar-titulo"));
        inputTitulo.Clear();
        inputTitulo.SendKeys("Título actualizado");

        var inputDesc = FindVisible(By.CssSelector(".input-editar-desc"));
        inputDesc.Clear();
        inputDesc.SendKeys("Descripción actualizada");

        FindVisible(By.CssSelector(".btn-guardar-edicion")).Click();

        var cardActualizada = WaitForCardWithText("Título actualizado", "Descripción actualizada");
        Assert.That(cardActualizada.Text, Does.Contain("Título actualizado"));
        Assert.That(cardActualizada.Text, Does.Contain("Descripción actualizada"));
    }

    [Test, Order(14)]
    public void HU05_Escenario14_CancelarEdicionNoModificaLaTarea()
    {
        LoginAsAdmin();
        CrearTareaUi("Título sin cambios", "Desc original");
        Wait.Until(d => d.FindElements(By.CssSelector(".tarea-card")).Count == 1);

        FindVisible(By.CssSelector(".tarea-card .btn-editar")).Click();
        var inputTitulo = FindVisible(By.CssSelector(".input-editar-titulo"));
        inputTitulo.Clear();
        inputTitulo.SendKeys("Cambio descartado");

        FindVisible(By.CssSelector(".btn-cancelar-edicion")).Click();

        var card = WaitForCardWithText("Título sin cambios");
        Assert.That(card.Text, Does.Contain("Título sin cambios"));
        Assert.That(card.Text, Does.Not.Contain("Cambio descartado"));
    }

    [Test, Order(15)]
    public void HU05_Escenario15_EliminarTareaExistenteLaQuitaDeLaLista()
    {
        LoginAsAdmin();
        CrearTareaUi("Tarea temporal", "Se eliminará");
        Wait.Until(d => d.FindElements(By.CssSelector(".tarea-card")).Count == 1);

        FindVisible(By.CssSelector(".tarea-card .btn-eliminar")).Click();
        Wait.Until(d => d.FindElements(By.CssSelector(".tarea-card")).Count == 0);
        Assert.That(Driver.FindElements(By.CssSelector(".tarea-card")), Is.Empty);
    }
}