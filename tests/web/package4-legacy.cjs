// Reopen a synthetic P3 preliminary after migration and recalculate its legacy input references.
const {chromium}=require(process.env.CARTERA_PLAYWRIGHT_PATH||'playwright');
const fs=require('node:fs'),assert=require('node:assert/strict');
const old=JSON.parse(fs.readFileSync('tmp/package3-web/results.json','utf8'));
const base=process.env.CARTERA_BASE_URL||'https://localhost:7246';
(async()=>{const browser=await chromium.launch({channel:'chrome',headless:true});try{
 const p=await browser.newPage({viewport:{width:1600,height:1100}});p.setDefaultTimeout(25000);const errors=[];p.on('pageerror',e=>errors.push(e.message.split('\n')[0]));
 await p.goto(base+'/Account/Login');await p.locator('[name="Input.Email"]').fill(old.accounts.operator);await p.locator('[name="Input.Password"]').fill(process.env.CARTERA_REVIEW_OPERATOR_PASSWORD);await p.getByRole('button',{name:'Ingresar',exact:true}).click();await p.waitForURL(base+'/');
 await p.goto(base+'/cartera/conciliacion');await p.locator('fieldset:not([disabled])').first().waitFor();await p.getByLabel('Relación',{exact:true}).selectOption(old.relation);await p.getByLabel('Período',{exact:true}).selectOption(old.period);const heading=p.getByRole('heading',{name:/Revisión \d+ — Preliminar válido/});await heading.waitFor();const before=Number((await heading.textContent()).match(/\d+/)[0]);
 await p.getByRole('button',{name:'Cruces manuales',exact:true}).click();await p.getByRole('button',{name:'Editar grupo',exact:true}).first().waitFor();const groups=await p.getByRole('button',{name:'Editar grupo',exact:true}).count();assert.equal(groups,6);
 await p.getByRole('button',{name:'Recalcular mismas entradas',exact:true}).click();await p.getByText('Nueva revisión preliminar guardada.',{exact:true}).waitFor();await p.getByRole('heading',{name:`Revisión ${before+1} — Preliminar válido`,exact:true}).waitFor();assert.equal(await p.getByRole('button',{name:'Editar grupo',exact:true}).count(),groups);assert.deepEqual(errors,[]);
 await p.screenshot({path:'tmp/package4-web/legacy-p3-recalculated.png',fullPage:true});fs.writeFileSync('tmp/package4-web/legacy-results.json',JSON.stringify({checks:['preliminar-p3-recalculado-con-entradas-legacy'],relation:old.relation,period:old.period,before,after:before+1,groups,errors},null,2));console.log('VERIFICADO preliminar-p3-recalculado-con-entradas-legacy');
}finally{await browser.close();}})().catch(e=>{console.error(e.message.split('\n')[0]);process.exitCode=1;});
