// Synthetic end-to-end acceptance. Credentials come only from the caller's environment.
const { chromium } = require(process.env.CARTERA_PLAYWRIGHT_PATH || 'playwright');
const fs = require('node:fs');
const path = require('node:path');
const assert = require('node:assert/strict');
const base = process.env.CARTERA_BASE_URL || 'https://localhost:7246';
const out = process.env.CARTERA_WEB_RESULTS || path.resolve('tmp/package2-web');
const tag = Date.now().toString(36);
const tenant = { name: 'Paquete 2 sintético ' + tag, email: 'p2.admin.' + tag + '@ejemplo.test' };
const other = { name: 'Paquete 2 aislado ' + tag, email: 'p2.otro.' + tag + '@ejemplo.test' };
const operator = { name: 'Operador sintético ' + tag, email: 'p2.operador.' + tag + '@ejemplo.test' };
const checks = [], errors = [];
const passwords = { tenant: process.env.CARTERA_REVIEW_TENANT_PASSWORD, operator: process.env.CARTERA_REVIEW_OPERATOR_PASSWORD };
async function ready(page) { await page.locator('fieldset:not([disabled])').first().waitFor(); }
async function shot(name, page) {
  await page.screenshot({ path: path.join(out, checks.length + '-' + name + '.png'), fullPage: true });
  checks.push(name); console.log('VERIFICADO', name);
  fs.writeFileSync(path.join(out, 'results.json'), JSON.stringify({ checks, syntheticAccounts: { tenant, other, operator }, errors }, null, 2));
}
async function login(browser, email, password) {
  const context = await browser.newContext({ viewport: { width: 1440, height: 1000 } });
  const page = await context.newPage();
  page.setDefaultTimeout(15000); page.setDefaultNavigationTimeout(20000);
  page.on('pageerror', e => errors.push(e.message));
  await page.goto(base + '/Account/Login');
  await page.locator('[name="Input.Email"]').fill(email); await page.locator('[name="Input.Password"]').fill(password);
  await page.getByRole('button', { name: 'Ingresar', exact: true }).click(); await page.waitForURL(base + '/');
  return { context, page };
}
async function createTenant(page, data) {
  await page.goto(base + '/admin/tenants'); await ready(page);
  await page.getByLabel('Nombre del tenant', { exact: true }).fill(data.name);
  await page.getByLabel('Correo verificado del administrador', { exact: true }).fill(data.email);
  await page.locator('input[type=password]').fill(passwords.tenant);
  await page.getByRole('button', { name: 'Crear tenant', exact: true }).click(); await page.getByRole('cell', { name: data.name, exact: true }).waitFor();
}
async function csv(page, label, name, content) {
  await page.getByLabel(label, { exact: true }).setInputFiles({ name, mimeType: 'text/csv', buffer: Buffer.from(content, 'utf8') });
}
(async () => {
  fs.mkdirSync(out, { recursive: true });
  const browser = await chromium.launch({ channel: 'chrome', headless: true });
  try {
    const host = await login(browser, process.env.CARTERA_REVIEW_HOST_EMAIL, process.env.CARTERA_REVIEW_HOST_PASSWORD);
    await createTenant(host.page, tenant); await createTenant(host.page, other);
    assert.equal(await host.page.getByRole('link', { name: 'Importación y pendientes', exact: true }).count(), 0);
    await shot('tenant-sintetico-y-permisos-host', host.page);
    const admin = await login(browser, tenant.email, passwords.tenant); const p = admin.page;
    await p.goto(base + '/cartera/relaciones'); await ready(p);
    await p.getByLabel('Nombre', { exact: true }).fill('Entidad sintética ' + tag);
    await p.getByRole('button', { name: 'Crear entidad', exact: true }).click(); await p.getByRole('status').filter({ hasText: 'Entidad guardada.' }).waitFor();
    await p.getByLabel('Tipo', { exact: true }).selectOption('Processor');
    await p.getByLabel('Nombre', { exact: true }).fill('Procesadora sintética ' + tag);
    await p.getByRole('button', { name: 'Crear entidad', exact: true }).click(); await p.getByRole('cell', { name: 'Procesadora sintética ' + tag, exact: true }).waitFor();
    const entityId = await p.getByLabel('Entidad', { exact: true }).locator('option').nth(1).getAttribute('value');
    const processorId = await p.getByLabel('Procesadora', { exact: true }).locator('option').nth(1).getAttribute('value');
    for (const currency of ['TST', 'TS2']) {
      await p.getByLabel('Nombre de relación', { exact: true }).fill('Relación ' + currency + ' ' + tag);
      await p.getByLabel('Entidad', { exact: true }).selectOption(entityId); await p.getByLabel('Procesadora', { exact: true }).selectOption(processorId);
      await p.getByLabel('Moneda', { exact: true }).fill(currency); await p.getByRole('button', { name: 'Crear relación', exact: true }).click();
      await p.getByRole('cell', { name: currency, exact: true }).waitFor();
    }
    await shot('entidades-y-dos-relaciones', p);
    await p.getByRole('row').filter({ has: p.getByRole('cell', { name: 'TST', exact: true }) }).getByRole('link', { name: 'Configurar versiones' }).click(); await ready(p);
    const relation = new URL(p.url()).pathname.split('/').pop();
    const published = await p.getByLabel('Versión', { exact: true }).inputValue();
    await p.getByRole('button', { name: 'Correspondencias', exact: true }).click();
    await csv(p, 'Importar catálogo CSV (UTF-8, cabecera, hasta 2 MiB)', 'correspondencias.csv', 'descrip;asiento\r\nTexto A;Asiento A\r\nTexto A;Asiento B\r\nTexto B;Asiento A\r\n');
    await p.getByText('CSV validado en el borrador. Guarde para persistir.', { exact: true }).waitFor();
    await p.getByLabel('Buscar', { exact: true }).fill('Texto B'); await p.waitForFunction(() => document.querySelectorAll('input[aria-label="Descripción procesadora"]').length === 1); assert.equal(await p.getByLabel('Descripción procesadora', { exact: true }).count(), 1);
    await p.getByLabel('Buscar', { exact: true }).fill(''); await shot('correspondencias-csv-y-filtro', p);
    await p.getByRole('button', { name: 'Cancelables', exact: true }).click();
    for (const side of ['Entity', 'Processor']) {
      await p.getByLabel('Lado', { exact: true }).selectOption(side);
      await csv(p, 'Importar catálogo CSV (UTF-8, cabecera, hasta 2 MiB)', 'cancelables-' + side + '.csv', 'asiento\r\nDescripción autorizada ' + side + '\r\n');
      await p.getByLabel('Descripción cancelable', { exact: true }).waitFor();
    }
    await shot('catalogos-independientes', p);
    await p.getByRole('button', { name: 'Normalización', exact: true }).click(); await p.getByRole('button', { name: 'Agregar transformación', exact: true }).click();
    await p.getByLabel('Operación', { exact: true }).selectOption('MovePrefix'); await p.getByLabel('Buscar / marcador', { exact: true }).fill('_MARCADOR'); await p.getByLabel('Reemplazo / prefijo', { exact: true }).fill('PREFIJO_');
    await p.getByRole('button', { name: 'Perfiles de entrada', exact: true }).click(); await p.getByLabel('Tipo', { exact: true }).selectOption('4'); await p.waitForFunction(() => document.querySelectorAll('tbody tr').length === 9); assert.equal(await p.getByRole('row').count(), 10);
    await p.getByLabel('Tipo', { exact: true }).selectOption('0'); await p.waitForFunction(() => document.querySelectorAll('tbody tr').length === 6); assert.equal(await p.getByLabel('Separador decimal', { exact: true }).inputValue(), '.');
    await shot('perfil-entrada-y-manuales-configurables', p);
    await p.getByRole('button', { name: 'Perfiles de salida', exact: true }).click(); await p.getByLabel('Prefijo', { exact: true }).fill('sintetico_');
    await p.getByRole('button', { name: 'Previsualizar datos sintéticos', exact: true }).click(); await p.locator('pre').filter({ hasText: '00001' }).waitFor(); await shot('editor-y-preview-exportacion', p);
    await p.getByRole('button', { name: 'Guardar borrador', exact: true }).click(); await p.getByText('Borrador validado y guardado.', { exact: true }).waitFor();
    await p.getByRole('button', { name: 'Validar y publicar', exact: true }).click(); await p.getByText('Versión publicada. Los cambios futuros requieren una copia.', { exact: true }).waitFor();
    const download = await p.evaluate(async ({ relation, published }) => {
      const r = await fetch(`/api/configuration/${relation}/${published}/catalog/Correspondences`); return { status: r.status, text: await r.text() };
    }, { relation, published }); assert.equal(download.status, 200); assert(download.text.includes('Texto B'));
    await shot('version-publicada-inmutable-y-exportacion-csv', p);
    await p.getByRole('button', { name: 'Copiar a nueva versión', exact: true }).click(); await p.getByText('Copia creada como nuevo borrador.', { exact: true }).waitFor(); assert.notEqual(await p.getByLabel('Versión', { exact: true }).inputValue(), published);
    await shot('nueva-version-borrador', p);
    await p.goto(base + '/tenant/usuarios'); await ready(p); await p.getByLabel('Nombre', { exact: true }).fill(operator.name); await p.getByLabel('Correo verificado', { exact: true }).fill(operator.email); await p.locator('input[type=password]').fill(passwords.operator); await p.locator('select').first().selectOption('Operator'); await p.getByRole('button', { name: 'Crear usuario', exact: true }).click(); await p.getByRole('cell').filter({ hasText: operator.email }).waitFor();
    const op = await login(browser, operator.email, passwords.operator); const o = op.page;
    assert.equal(await o.getByRole('link', { name: 'Entidades y relaciones', exact: true }).count(), 0);
    const denied = await o.evaluate(async ({ relation, published }) => (await fetch(`/api/configuration/${relation}/${published}/catalog/Correspondences`)).status, { relation, published }); assert.equal(denied, 403);
    await o.goto(base + '/cartera/importaciones'); await ready(o); await o.getByLabel('Relación', { exact: true }).selectOption(relation);
    await o.getByLabel('Fecha de conciliación', { exact: true }).fill('2026-01-05'); await o.getByLabel('Inicio de período', { exact: true }).fill('2026-01-02'); await o.getByLabel('Fin de período', { exact: true }).fill('2026-01-05'); await o.getByRole('button', { name: 'Crear período', exact: true }).click(); await o.getByText('Período abierto creado.', { exact: true }).waitFor();
    await o.getByLabel('Versión publicada', { exact: true }).selectOption(published);
    const original = 'a;b;c;0;99;f;g;h;4\r\nC;02/01/2026;03/01/2026;Texto_MARCADORresto;0000123;12.50\r\nC;02/01/2026;03/01/2026;Texto_MARCADORresto;0000123;12.5000\r\nD;02/01/2026;03/01/2026;Negativo;0000000;-5.25\r\nC;02/01/2026;03/01/2026;Cero;0000001;0\r\n';
    for (const kind of ['InitialEntity', 'InitialProcessor', 'Entity', 'Processor']) {
      await o.getByLabel('Tipo de archivo', { exact: true }).selectOption(kind);
      await csv(o, 'Archivo (CSV, TXT o TSV, hasta 32 MiB)', 'movimientos-' + kind + '.csv', original);
      await o.getByText('Archivo importado. Revise sus controles contables.', { exact: true }).waitFor();
      await o.getByRole('heading', { name: 'Controles: movimientos-' + kind + '.csv', exact: true }).waitFor();
      assert.equal(await o.getByRole('cell', { name: 'PREFIJO_Texto', exact: false }).count(), 2); assert(await o.getByText('Diferencia de saldo:', { exact: false }).count());
      await shot('importacion-' + kind, o);
    }
    await csv(o, 'Archivo (CSV, TXT o TSV, hasta 32 MiB)', 'repetido.csv', original); await o.getByText('Este archivo ya fue importado para la relación y tipo seleccionados.', { exact: true }).waitFor(); await shot('reimportacion-detectada', o);
    await csv(o, 'Archivo (CSV, TXT o TSV, hasta 32 MiB)', 'invalido.csv', 'tipo;fecha_inicial;fecha_final;descripcion;referencia;monto\r\nC;31/02/2026;03/03/2026;Inválido;0001;1\r\n');
    await o.getByText('Registro 2: Fecha inválida para los formatos del perfil.', { exact: true }).waitFor(); assert.equal(await o.locator('section tbody tr').count(), 0); await shot('archivo-invalido-sin-filas-parciales', o);
    const originalLink = await o.getByRole('link', { name: 'Descargar original protegido', exact: true }).getAttribute('href');
    const isolated = await login(browser, other.email, passwords.tenant); await isolated.page.goto(base + '/cartera/relaciones'); await ready(isolated.page); assert.equal(await isolated.page.getByRole('link', { name: 'Configurar versiones', exact: true }).count(), 0);
    assert.equal(await isolated.page.evaluate(async url => (await fetch(url)).status, originalLink), 404); await shot('aislamiento-tenant-archivos-y-configuracion', isolated.page);
    await p.goto(base + '/tenant/auditoria'); await p.getByRole('heading', { name: 'Auditoría del tenant', exact: true }).waitFor(); await p.getByText('import.imported', { exact: true }).first().waitFor(); await shot('auditoria-de-configuracion-e-importacion', p);
    await o.setViewportSize({ width: 390, height: 844 }); await o.goto(base + '/cartera/importaciones'); await ready(o); await shot('vista-movil', o);
    assert.deepEqual(errors, []); console.log('PAQUETE_2_WEB_CORRECTO', checks.length);
  } catch (e) { console.error(e.message); for (const context of browser.contexts()) for (const p of context.pages()) { try { await p.screenshot({ path: path.join(out, 'error-' + browser.contexts().indexOf(context) + '.png'), fullPage: true }); } catch {} } process.exitCode = 1; }
  finally { await browser.close(); }
})();
