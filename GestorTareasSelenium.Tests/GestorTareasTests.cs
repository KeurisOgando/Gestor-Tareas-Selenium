using NUnit.Framework;
using OpenQA.Selenium;
using OpenQA.Selenium.Support.UI;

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

    private void WaitForCounters(int total, int pendientes, int completadas)
    {
        Wait.Until(d =>
        {
            var t = d.FindElement(By.Id("contadorTotal")).Text;
            var p = d.FindElement(By.Id("contadorPendientes")).Text;
            var c = d.FindElement(By.Id("contadorCompletadas")).Text;
            return t == $"Total: {total}" &&
                   p == $"Pendientes: {pendientes}" &&
                   c == $"Completadas: {completadas}";
        });
    }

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
        FindVisible(By.CssSelector(".tarea-card .btn-confirmar-eliminar")).Click();

        Wait.Until(d => d.FindElements(By.CssSelector(".tarea-card")).Count == 0);
        Assert.That(Driver.FindElements(By.CssSelector(".tarea-card")), Is.Empty);
    }

    [Test, Order(16)]
    public void HU06_Escenario16_BuscarTareaPorPalabraClaveFiltraPorTituloODescripcion()
    {
        LoginAsAdmin();
        CrearTareaUi("Revisar informe mensual", "Datos de ventas");
        Wait.Until(d => d.FindElements(By.CssSelector(".tarea-card")).Count == 1);

        CrearTareaUi("Comprar insumos", "Papel y tinta para impresora");
        Wait.Until(d => d.FindElements(By.CssSelector(".tarea-card")).Count == 2);

        var inputBuscar = FindVisible(By.Id("txtBuscarTarea"));
        inputBuscar.SendKeys("IMPRESORA");

        Wait.Until(d => d.FindElements(By.CssSelector(".tarea-card")).Count == 1);
        Assert.That(FindVisible(By.CssSelector(".tarea-card")).Text, Does.Contain("Comprar insumos"));

        inputBuscar.SendKeys(Keys.Control + "a");
        inputBuscar.SendKeys(Keys.Backspace);
        Wait.Until(d => d.FindElements(By.CssSelector(".tarea-card")).Count == 2);
    }

    [Test, Order(17)]
    public void HU06_Escenario17_BusquedaCombinadaConFiltroDeEstado()
    {
        LoginAsAdmin();
        CrearTareaUi("Auditoria interna", "Pendiente de revision");
        Wait.Until(d => d.FindElements(By.CssSelector(".tarea-card")).Count == 1);

        CrearTareaUi("Auditoria externa", "Ya finalizada");
        Wait.Until(d => d.FindElements(By.CssSelector(".tarea-card")).Count == 2);

        var segundaCard = Driver.FindElements(By.CssSelector(".tarea-card"))[1];
        segundaCard.FindElement(By.XPath(".//button[normalize-space()='Completar']")).Click();
        Wait.Until(d => d.FindElements(By.CssSelector(".tarea-titulo.completada")).Count == 1);

        FindVisible(By.Id("filtroCompletadas")).Click();
        var inputBuscar = FindVisible(By.Id("txtBuscarTarea"));
        inputBuscar.SendKeys("auditoria");

        Wait.Until(d => d.FindElements(By.CssSelector(".tarea-card")).Count == 1);
        Assert.That(FindVisible(By.CssSelector(".tarea-card")).Text, Does.Contain("Auditoria externa"));
    }

    [Test, Order(18)]
    public void HU06_Escenario18_BusquedaSinCoincidenciasYEspaciosNoAlteraLasTareas()
    {
        LoginAsAdmin();
        CrearTareaUi("Planificar sprint", "Reunion de equipo");
        Wait.Until(d => d.FindElements(By.CssSelector(".tarea-card")).Count == 1);

        var inputBuscar = FindVisible(By.Id("txtBuscarTarea"));
        inputBuscar.SendKeys("inexistente123");
        Wait.Until(d => d.FindElements(By.CssSelector(".tarea-card")).Count == 0);

        inputBuscar.Clear();
        inputBuscar.SendKeys("   ");
        Wait.Until(d => d.FindElements(By.CssSelector(".tarea-card")).Count == 1);
        Assert.That(FindVisible(By.CssSelector(".tarea-card")).Text, Does.Contain("Planificar sprint"));
    }

    [Test, Order(19)]
    public void HU07_Escenario19_CrearTareaConPrioridadPredeterminadaMedia()
    {
        LoginAsAdmin();
        var selectPrioridad = new SelectElement(FindVisible(By.Id("prioridad")));
        Assert.That(selectPrioridad.SelectedOption.GetAttribute("value"), Is.EqualTo("Media"));

        CrearTareaUi("Tarea prioridad normal", "Sin cambiar selector");
        var card = WaitForCardWithText("Tarea prioridad normal", "Prioridad: Media");
        Assert.That(card.Text, Does.Contain("Prioridad: Media"));
    }

    [Test, Order(20)]
    public void HU07_Escenario20_CrearTareaConPrioridadAltaYActualizarABaja()
    {
        LoginAsAdmin();
        CrearTareaUi("Corregir fallo critico", "Urgente en produccion", "Alta");

        var card = WaitForCardWithText("Corregir fallo critico", "Prioridad: Alta");
        card.FindElement(By.CssSelector(".btn-editar")).Click();

        var selectEditar = new SelectElement(FindVisible(By.CssSelector(".select-editar-prioridad")));
        Assert.That(selectEditar.SelectedOption.GetAttribute("value"), Is.EqualTo("Alta"));
        selectEditar.SelectByValue("Baja");

        FindVisible(By.CssSelector(".btn-guardar-edicion")).Click();

        var cardActualizada = WaitForCardWithText("Corregir fallo critico", "Prioridad: Baja");
        Assert.That(cardActualizada.Text, Does.Contain("Prioridad: Baja"));
    }

    [Test, Order(21)]
    public void HU07_Escenario21_CancelarEdicionDePrioridadMantieneValorAnterior()
    {
        LoginAsAdmin();
        CrearTareaUi("Revisar servidor", "Mantenimiento", "Alta");

        var card = WaitForCardWithText("Revisar servidor", "Prioridad: Alta");
        card.FindElement(By.CssSelector(".btn-editar")).Click();

        var selectEditar = new SelectElement(FindVisible(By.CssSelector(".select-editar-prioridad")));
        selectEditar.SelectByValue("Baja");
        FindVisible(By.CssSelector(".btn-cancelar-edicion")).Click();

        var cardSinCambios = WaitForCardWithText("Revisar servidor", "Prioridad: Alta");
        Assert.That(cardSinCambios.Text, Does.Contain("Prioridad: Alta"));
    }

    [Test, Order(22)]
    public void HU08_Escenario22_ContadoresInicianEnCeroAlEntrarAlPanel()
    {
        LoginAsAdmin();
        WaitForCounters(0, 0, 0);

        Assert.That(FindVisible(By.Id("contadorTotal")).Text, Is.EqualTo("Total: 0"));
        Assert.That(FindVisible(By.Id("contadorPendientes")).Text, Is.EqualTo("Pendientes: 0"));
        Assert.That(FindVisible(By.Id("contadorCompletadas")).Text, Is.EqualTo("Completadas: 0"));
    }

    [Test, Order(23)]
    public void HU08_Escenario23_ContadoresSeActualizanAlCrearYCompletarTareas()
    {
        LoginAsAdmin();
        CrearTareaUi("Tarea A", "Primera");
        WaitForCounters(1, 1, 0);

        CrearTareaUi("Tarea B", "Segunda");
        WaitForCounters(2, 2, 0);

        var primeraCard = Driver.FindElements(By.CssSelector(".tarea-card"))[0];
        primeraCard.FindElement(By.XPath(".//button[normalize-space()='Completar']")).Click();
        WaitForCounters(2, 1, 1);

        FindVisible(By.CssSelector(".tarea-card")).FindElement(By.XPath(".//button[normalize-space()='Marcar pendiente']")).Click();
        WaitForCounters(2, 2, 0);
    }

    [Test, Order(24)]
    public void HU08_Escenario24_ContadoresReflejanEliminacionSinValoresNegativos()
    {
        LoginAsAdmin();
        CrearTareaUi("Tarea unica", "Para borrar");
        WaitForCounters(1, 1, 0);

        FindVisible(By.CssSelector(".tarea-card .btn-eliminar")).Click();
        FindVisible(By.CssSelector(".tarea-card .btn-confirmar-eliminar")).Click();
        WaitForCounters(0, 0, 0);
    }

    [Test, Order(25)]
    public void HU09_Escenario25_CancelarConfirmacionDeEliminacionConservaLaTarea()
    {
        LoginAsAdmin();
        CrearTareaUi("Tarea protegida", "No debe borrarse al cancelar");
        Wait.Until(d => d.FindElements(By.CssSelector(".tarea-card")).Count == 1);

        FindVisible(By.CssSelector(".tarea-card .btn-eliminar")).Click();
        var panelConfirmacion = FindVisible(By.CssSelector(".tarea-card .panel-confirmacion"));
        Assert.That(panelConfirmacion.Text, Does.Contain("Tarea protegida"));

        FindVisible(By.CssSelector(".tarea-card .btn-cancelar-eliminar")).Click();
        Wait.Until(d => d.FindElements(By.CssSelector(".tarea-card .panel-confirmacion")).Count == 0);
        Assert.That(Driver.FindElements(By.CssSelector(".tarea-card")).Count, Is.EqualTo(1));
    }

    [Test, Order(26)]
    public void HU09_Escenario26_ConfirmarEliminacionBorraLaTareaDefinitivamente()
    {
        LoginAsAdmin();
        CrearTareaUi("Tarea para confirmar borrado", "Eliminar");
        Wait.Until(d => d.FindElements(By.CssSelector(".tarea-card")).Count == 1);

        FindVisible(By.CssSelector(".tarea-card .btn-eliminar")).Click();
        FindVisible(By.CssSelector(".tarea-card .btn-confirmar-eliminar")).Click();

        Wait.Until(d => d.FindElements(By.CssSelector(".tarea-card")).Count == 0);
        var mensaje = WaitForNonEmptyElement(By.Id("mensaje"));
        Assert.That(GetElementTextOrContent(mensaje), Does.Contain("eliminada"));
    }

    [Test, Order(27)]
    public void HU09_Escenario27_EliminarTareaInexistentePorApiRetornaNoEncontrada()
    {
        using var client = new HttpClient { BaseAddress = new Uri(BaseUrl) };
        var resp = client.DeleteAsync("/api/tareas/9999").GetAwaiter().GetResult();
        Assert.That((int)resp.StatusCode, Is.EqualTo(404));
    }

    [Test, Order(28)]
    public void HU10_Escenario28_CambioContrasenaExitosoPermiteIniciarSesionConNuevaClave()
    {
        var usuarioTemp = $"usr_{Guid.NewGuid().ToString("N")[..8]}";

        FindVisible(By.Id("btnIrRegistro")).Click();
        FindVisible(By.Id("txtNuevoUsuario")).SendKeys(usuarioTemp);
        FindVisible(By.Id("txtNuevaPassword")).SendKeys("claveInicial");
        FindVisible(By.Id("txtConfirmarPassword")).SendKeys("claveInicial");
        FindVisible(By.Id("btnRegistrar")).Click();

        Wait.Until(d => d.FindElement(By.Id("vistaLogin")).Displayed);
        FindVisible(By.Id("txtPassword")).SendKeys("claveInicial");
        FindVisible(By.Id("btnLogin")).Click();
        Wait.Until(d => d.FindElement(By.Id("seccionTareas")).Displayed);

        FindVisible(By.Id("btnAbrirCambioPassword")).Click();
        FindVisible(By.Id("txtPasswordActual")).SendKeys("claveInicial");
        FindVisible(By.Id("txtCambioNuevaPassword")).SendKeys("nuevaClave99");
        FindVisible(By.Id("txtCambioConfirmarPassword")).SendKeys("nuevaClave99");
        FindVisible(By.Id("btnGuardarPassword")).Click();

        var mensaje = WaitForNonEmptyElement(By.Id("mensaje"));
        Assert.That(GetElementTextOrContent(mensaje), Does.Contain("Contrasena actualizada correctamente"));

        FindVisible(By.Id("btnLogout")).Click();
        Wait.Until(d => d.FindElement(By.Id("vistaBienvenida")).Displayed);

        FindVisible(By.Id("btnIrLogin")).Click();
        FindVisible(By.Id("txtUsuario")).SendKeys(usuarioTemp);
        FindVisible(By.Id("txtPassword")).SendKeys("nuevaClave99");
        FindVisible(By.Id("btnLogin")).Click();
        Wait.Until(d => d.FindElement(By.Id("seccionTareas")).Displayed);
        Assert.That(FindVisible(By.Id("lblUsuarioActivo")).Text, Does.Contain(usuarioTemp));
    }

    [Test, Order(29)]
    public void HU10_Escenario29_CambioContrasenaFallaCuandoClaveActualEsIncorrecta()
    {
        LoginAsAdmin();
        FindVisible(By.Id("btnAbrirCambioPassword")).Click();
        FindVisible(By.Id("txtPasswordActual")).SendKeys("claveErronea");
        FindVisible(By.Id("txtCambioNuevaPassword")).SendKeys("nueva123");
        FindVisible(By.Id("txtCambioConfirmarPassword")).SendKeys("nueva123");
        FindVisible(By.Id("btnGuardarPassword")).Click();

        var mensaje = WaitForNonEmptyElement(By.Id("mensaje"));
        Assert.That(GetElementTextOrContent(mensaje), Does.Contain("La contrasena actual es incorrecta"));
    }

    [Test, Order(30)]
    public void HU10_Escenario30_CambioContrasenaFallaCuandoConfirmacionNoCoincideORangoInvalido()
    {
        LoginAsAdmin();
        FindVisible(By.Id("btnAbrirCambioPassword")).Click();
        FindVisible(By.Id("txtPasswordActual")).SendKeys("1234");
        FindVisible(By.Id("txtCambioNuevaPassword")).SendKeys("claveA");
        FindVisible(By.Id("txtCambioConfirmarPassword")).SendKeys("claveB");
        FindVisible(By.Id("btnGuardarPassword")).Click();

        var mensaje = WaitForNonEmptyElement(By.Id("mensaje"));
        Assert.That(GetElementTextOrContent(mensaje), Does.Contain("La nueva contrasena y su confirmacion no coinciden"));

        FindVisible(By.Id("txtCambioNuevaPassword")).Clear();
        FindVisible(By.Id("txtCambioNuevaPassword")).SendKeys("123");
        FindVisible(By.Id("txtCambioConfirmarPassword")).Clear();
        FindVisible(By.Id("txtCambioConfirmarPassword")).SendKeys("123");
        FindVisible(By.Id("btnGuardarPassword")).Click();

        mensaje = WaitForNonEmptyElement(By.Id("mensaje"));
        Assert.That(GetElementTextOrContent(mensaje), Does.Contain("La nueva contrasena debe tener entre 4 y 20 caracteres"));
    }
}