# TakiOne POS — Documento Maestro de Contexto, Cambios y Pendientes

> **Fecha de actualización:** 2026-12-04  
> **Solución:** `TakiOneWUI.slnx`  
> **Stack:** .NET 10 · WinUI 3 (Windows App SDK) · ASP.NET Core 10 Minimal API (`TakiOne.MpGateway.Api`) · SQL Server (`TakiOneBD`) · EF Core Database-First (3FN) · xUnit v3  
> **Estado actual:** BD local `localhost\TakiOneBD` migrada y sincronizada (**43 tablas + 5 vistas = 48 entidades EF Core**).

---

## 1. Contexto General del Proyecto y Evolución

**TakiOne POS** es un sistema de Punto de Venta de escritorio para México (instalación local por tienda, arquitectura offline-first preparada para multisucursal mediante `SyncId`), diseñado bajo enfoque **Database-First** con SQL Server normalizado en **3FN**.

### Hitos completados
1. **Base de Datos `TakiOneBD` (3FN, 6 esquemas: `core`, `inv`, `promo`, `prov`, `pos`, `mp`) y EF Core Database-First.**
2. **Backend modular completo:** Auth (Setup inicial, correo/contraseña PBKDF2-SHA512, acceso táctil PIN 4–8 dígitos, `AdminPinVerifier`, roles `ADMIN`/`VENDEDOR`), Inventario, Departamentos + Subdepartamentos, Promociones, Ventas, Pedidos con Anticipo, Cortes de Caja, Flujo de Efectivo contable, Compras, Devoluciones, Proveedores, Órdenes de Compra, Reportes y Hardware ESC/POS + Spooler.
3. **Mercado Pago Point seguro (`TakiOne.MpGateway.Api`):** OAuth 2.0 + PKCE (`S256`), AES-GCM, auto-refresh, Stores/POS/Terminals y **Orders API (`/v1/orders`)** sin secretos en desktop.
4. **UI/UX Táctil Minimalista y Teclados Virtuales Integrados:** `NumPadControl` + `TouchKeyboardControl` QWERTY español, reflow automático sin espacios muertos, Hub de Menú en 2 toques, catálogo visual A–Z, venta por monto libre, Cortes de Caja (sin sesiones obligatorias) y reportes con filtros rápidos.
5. **Última actualización (6 requerimientos consolidados — 2026-12-04):**
   - **Modo Calculadora opcional en `NumPadControl`** (habilitado solo en `PosMainPage`) con motor `CalculatorEngine` y botón **"+ Agregar como General"** respaldado por el producto de sistema `GENERAL` (`inv.Productos`) y `pos.DetalleVentas.DescripcionPersonalizada`.
   - **Subdepartamentos en `inv.Departamentos`** (máximo 1 subnivel, N subdepartamentos) con `DepartamentoPadreId`, `UQ_Departamentos_NegocioNombre` por `(NegocioId, DepartamentoPadreId, Nombre)`, trigger `TR_Departamentos_MaxUnNivelSubdepartamento` declarado en `TakiOneDbContext.Partial.cs`, administración en `InventoryPage`, selector jerárquico en `ProductEditorPage` y navegación en `PosMainPage`.
   - **Imágenes locales fuera de SQL Server (`ILocalImageStorageService` / `LocalImageStorageService`):** almacenamiento en `%LocalAppData%\TakiOnePOS\Images\{Products|Departments}`, `FileOpenPicker` nativo con HWND, limpieza al reemplazar/quitar y renderizado con `BitmapImage` + fallback a color/iniciales.
   - **Configuración simplificada de Impresora y Cajón en `HardwareSettingsPage`:** detección automática de impresoras Windows vía `winspool.drv` (`EnumPrintersW`), edición únicamente de impresora detectada, ancho de papel (`58 mm` / `80 mm`) e **impresión automática al cobrar** (conectada al cierre de venta en `PosMainViewModel` con comando de cajón estándar general `1B700019FA`).
   - **Separación de Flujo de Efectivo:** `CashFlowPage` enfocada exclusivamente en registro 1-tap y nueva vista `CashFlowHistoryPage` (`CashFlowReportViewModel`) en **Reportes y Auditoría** (solo `ADMIN`) con filtros por periodo, naturaleza, automáticos y estado de corte, más exportación CSV e impresión con `abrirCajon: false`.
   - **Eliminación total de Gastos Recurrentes:** eliminados tabla `pos.GastosRecurrentes`, vista `pos.vw_GastosRecurrentesPendientes`, columna `GastoRecurrenteId`, servicio, DTOs, ViewModel, página y referencias en toda la solución.
6. **Actualización operativa, auditoría y tickets (`20261204_04` — 2026-12-04):**
   - **Modal global unificado de cobro (`PaymentCheckoutModal`) y ventana persistente de Cambio (`CashChangeModal`):** cierre manual exclusivo mediante botón **"Cerrar"** (sin cierre externo ni temporizador), tipografía grande con **Total**, **Efectivo recibido**, **Cambio a entregar** y botón **"Reimprimir ticket"**; reutilizado en ventas (`PosMainPage`), anticipos (`CheckoutAdvanceOrderPage`), abonos y liquidaciones/entregas (`PendingOrdersPage`).
   - **Corte automático por cambio de día al iniciar sesión (`AuthService` + `CorteCajaService`):** cierra cronológicamente días calendario locales anteriores sin corte (`EsCorteAutomatico = 1`, `ConteoPendiente = 1`, sin abrir cajón), dejando el día actual limpio en `$0.00`, con captura posterior exclusiva de `EfectivoContado` en `CashClosingPage` y visualización de estado en `CashCutReportPage`.
   - **Separación de apertura manual y auditoría de cajón:** retirada de `CashClosingPage`; nueva vista dedicada `ManualDrawerOpenPage` (en *Operación y Caja*) y reporte `DrawerOpeningsReportPage` + `ReporteAperturasCajonService` (en *Reportes y Auditoría*, solo `ADMIN`).
   - **Control exclusivo de Administrador Principal (`core.Negocios` + `HardwareSettingsPage` + `CajaConfigService`):** política `PermitirAperturaCajonSinVenta` (validada en UI y backend `AperturaCajonService`), textos predeterminados de encabezado/pie del ticket (`TicketEncabezadoTexto`, `TicketPieTexto`) y logo local del negocio (`LocalImageStorageService.BusinessFolder` + `EscPosRasterEncoder` `GS v 0` monocromo con degradación segura).
   - **Rediseño de Pedidos con Anticipo:** `FechaEstimadaEntrega` opcional/eliminada de UI, eliminación de referencia externa manual en pedido, opción `DescontarInventario = false` (omite reserva, entrega y liberación de stock en `PedidoClienteService`), acceso exclusivo de registro desde el botón **"Anticipo"** del POS y acceso exclusivo al historial desde `MenuHubPage`.
7. **Redondeo de precios, Importación Excel, Ventanas de edición, Compras/Devoluciones separadas y Accesos Rápidos alfabéticos (`20261204_05` — 2026-12-04):**
   - **Redondeo de precios configurable (`core.Negocios.ModoRedondeoPrecio`):** 3 reglas exactas (`RedondeoEntero30`, `RedondeoMedio50`, `SinRedondeo`) implementadas en `CalculadoraMargenService`, aplicadas automáticamente en `ProductoService`, `ProductEditorPage`, `ProductEditWindow` y en importaciones Excel, con sección visible en `HardwareSettingsPage`.
   - **Importación de inventario desde Excel (`.xlsx`) en Configuración:** `ExcelInventoryImportService` (`ClosedXML 0.105.0`) + `ExcelInventoryImportPage` / `ExcelInventoryImportViewModel` accesible desde `MenuHubPage` (**Configuración**) y `HardwareSettingsPage`; `Stock` (`0` por defecto) y `Unidad` (`PZA` por defecto) estrictamente opcionales, autogeneración de código de barras, creación/asociación de departamentos/subdepartamentos, vista previa y resumen con `IToastNotificationService`.
   - **Edición en nueva ventana con botón "Desactivar":** clic en Producto o Departamento/Subdepartamento en `InventoryPage` abre `ProductEditWindow` o `DepartmentEditWindow` (`Microsoft.UI.Xaml.Window`), con botones **Guardar Cambios** y **Desactivar** (`Activo = false`), cierre automático y refresco de listas.
   - **Separación de Compras y Devoluciones:** reemplazo de `PurchasesReturnsPage` por `PurchasesPage` (`PurchasesViewModel` + `CompraService`) y `ReturnsPage` (`ReturnsViewModel` + `DevolucionService`) con rutas independientes en `NavigationService`, `MenuHubPage` y DI.
   - **Panel de Accesos Rápidos POS jerárquico y alfabético (`PosMainPage` + `AccesoRapidoPosService`):** raíz muestra únicamente departamentos principales activos ordenados A–Z; dentro de un departamento muestra primero subdepartamentos A–Z y después productos directos A–Z; dentro de un subdepartamento muestra sus productos A–Z con navegación de regreso.

---

## 2. Migraciones SQL Aplicadas

1. `database/migrations/20261128_01_mp_oauth_pkce_point.sql`
2. `database/migrations/20261128_02_cortes_caja_y_pos_touch.sql`
3. `database/migrations/20261204_03_subdeptos_general_sin_gastos_recurrentes.sql`
4. `database/migrations/20261204_04_cambio_corte_auto_cajon_pedidos_ticket.sql`
5. `database/migrations/20261204_05_redondeo_precios_negocios.sql`
6. Script maestro completo sincronizado: `database/TakiOneBD.sql`

---

## 3. Cosas Pendientes por Hacer (Backlog Priorizado)

### Prioridad Alta (Antes de Producción)
1. **Secretos y validación real de Mercado Pago Point (`MLM`):**
   - Configurar `ClientId`, `ClientSecret`, `EncryptionMasterKeyBase64` y `GatewayApiKey` mediante `dotnet user-secrets` o variables de entorno.
   - Validar OAuth + PKCE + esquema `takione://mp/oauth-done` y Orders API `/v1/orders` contra terminal física Point Smart.
2. **UI interactiva de cobro en vivo con Point Smart dentro del overlay de cobro:**
   - Mostrar estado en espera con polling de `ConsultarEstadoIntencionAsync` y cancelación en `PosMainPage`, `CheckoutAdvanceOrderPage` y `PendingOrdersPage`.
3. **Pruebas manuales completas en hardware real (Pantalla táctil + Teclado físico + Impresora térmica + Cajón).**

### Prioridad Media (UX y Operación Diaria)
4. **Editor visual de `pos.AccesosRapidosPos`** para agregar, reordenar y colorear accesos rápidos desde la app.
5. **Pagos mixtos en el overlay de cobro** (el backend ya soporta múltiples `PagoVentaRequestDto`).
6. **Homologar al estilo táctil plano minimalista las pantallas MVP restantes:** `FirstTimeSetupPage`, `UserSelectorPage`, `AdminLoginPage`, `CheckoutAdvanceOrderPage`, `PendingOrdersPage`, `OrdersHistoryPage`, `PromotionsPage`, `PromotionEditorPage`, `PurchasesReturnsPage`, `SuppliersPage`, `PurchaseOrdersPage`, `UsersSettingsPage`, `MercadoPagoLinkPage`.
7. **Limpieza de controles legados en desuso:** `NumericKeypad`, `TouchPinPad`, `CategoryTileButton`, `ProductCard`, `OAuthSelfServiceClient`.

### Prioridad Baja (Escalabilidad y Comercialización)
8. **Sincronización multisucursal persistente (*Outbox*)** en `MultiBranchSyncService` + API cloud para app móvil del Administrador.
9. **Licenciamiento comercial (UI de activación) y canal MSIX `.appinstaller`** para `AutoUpdateService`.
10. **Respaldos automáticos `.bak` de `TakiOneBD`, servicio Windows para `TakiOne.MpGateway.Api` y pruebas de integración transaccionales contra SQL Server.**
