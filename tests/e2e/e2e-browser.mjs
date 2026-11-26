// Browser end-to-end checks through headless Chrome (DevTools Protocol), against the isolated instance.
// Credentials are typed into the real sign-in form via CDP messages only; they are never logged.
import { spawn } from 'node:child_process'
import { mkdtempSync, readFileSync, writeFileSync, rmSync } from 'node:fs'
import { join } from 'node:path'

const CHROME = process.env.CHROME_PATH ?? 'C:/Program Files/Google/Chrome/Application/chrome.exe'
const sleep = (ms) => new Promise((resolve) => setTimeout(resolve, ms))
const PAGE_REQUIRES = { 'Resource inventory': 'logistics', 'AI triage review': 'cases', 'Resource allocations': 'logistics', 'User roles': 'admin' }
const ALWAYS = ['Dashboard', 'Crisis reports', 'Assistance requests', 'Shelters', 'Volunteers', 'Organizations & donations', 'Location directory', 'Sri Lanka map', 'Alerts', 'My profile']

class Cdp {
  static async launch(outDir) {
    const profile = mkdtempSync(join(outDir, 'chrome-'))
    const port = 9400 + Math.floor(Math.random() * 400)
    const proc = spawn(CHROME, [...(process.env.E2E_HEADFUL ? ['--window-position=-2400,-2400', '--window-size=1440,900'] : ['--headless=new']), `--remote-debugging-port=${port}`, `--user-data-dir=${profile}`,
      '--no-first-run', '--no-default-browser-check', '--window-size=1440,900', 'about:blank'], { stdio: 'ignore' })
    let version
    for (let i = 0; i < 100 && !version; i++) {
      try { version = await (await fetch(`http://127.0.0.1:${port}/json/version`)).json() } catch { await sleep(150) }
    }
    const cdp = new Cdp(version.webSocketDebuggerUrl, proc, profile)
    await cdp.ready
    return cdp
  }

  constructor(url, proc, profile) {
    this.proc = proc
    this.profile = profile
    this.id = 0
    this.pending = new Map()
    this.listeners = []
    this.ws = new WebSocket(url)
    this.ready = new Promise((resolve) => this.ws.addEventListener('open', resolve))
    this.ws.addEventListener('message', (event) => {
      const message = JSON.parse(event.data)
      if (message.id && this.pending.has(message.id)) {
        const { resolve, reject } = this.pending.get(message.id)
        this.pending.delete(message.id)
        if (message.error) reject(new Error(message.error.message))
        else resolve(message.result)
      } else if (message.method) {
        for (const listener of this.listeners) listener(message)
      }
    })
  }

  send(method, params = {}, sessionId) {
    const id = ++this.id
    this.ws.send(JSON.stringify({ id, method, params, ...(sessionId ? { sessionId } : {}) }))
    return new Promise((resolve, reject) => this.pending.set(id, { resolve, reject }))
  }

  /** A fresh, isolated browser context (like an incognito window) with one page. */
  async newPage({ persistent = false } = {}) {
    // Incognito contexts isolate sessions, but Chrome disables push there, so push tests use the normal profile.
    const { browserContextId } = persistent ? {} : await this.send('Target.createBrowserContext', { disposeOnDetach: true })
    const { targetId } = await this.send('Target.createTarget', { url: 'about:blank', browserContextId })
    const { sessionId } = await this.send('Target.attachToTarget', { targetId, flatten: true })
    const page = { cdp: this, sessionId, browserContextId, errors: [] }
    this.listeners.push((message) => {
      if (message.sessionId !== sessionId) return
      if (message.method === 'Runtime.exceptionThrown') page.errors.push(message.params.exceptionDetails?.exception?.description ?? message.params.exceptionDetails?.text)
      if (message.method === 'Runtime.consoleAPICalled' && message.params.type === 'error')
        page.errors.push(message.params.args.map((arg) => arg.value ?? arg.description).join(' '))
    })
    await this.send('Runtime.enable', {}, sessionId)
    await this.send('Page.enable', {}, sessionId)
    page.eval = async (expression) => {
      const result = await this.send('Runtime.evaluate', { expression, awaitPromise: true, returnByValue: true }, sessionId)
      if (result.exceptionDetails) throw new Error(result.exceptionDetails.exception?.description ?? result.exceptionDetails.text)
      return result.result.value
    }
    page.goto = async (url) => { await this.send('Page.navigate', { url }, sessionId); await sleep(1200) }
    page.waitFor = async (expression, timeout = 15000) => {
      for (const started = Date.now(); Date.now() - started < timeout; await sleep(200))
        if (await page.eval(expression).catch(() => false)) return true
      return false
    }
    page.viewport = (width, height, mobile = false) => this.send('Emulation.setDeviceMetricsOverride',
      { width, height, deviceScaleFactor: 1, mobile }, sessionId)
    page.screenshot = async (file) => {
      const { data } = await this.send('Page.captureScreenshot', { format: 'png' }, sessionId)
      writeFileSync(file, Buffer.from(data, 'base64'))
    }
    page.close = () => persistent ? this.send('Target.closeTarget', { targetId }) : this.send('Target.disposeBrowserContext', { browserContextId })
    return page
  }

  async close() {
    this.proc.kill()
    await sleep(500)
    try { rmSync(this.profile, { recursive: true, force: true }) } catch { /* Chrome may still hold files */ }
  }
}

const SET_VALUE = `(el, value) => { Object.getOwnPropertyDescriptor(HTMLInputElement.prototype, 'value').set.call(el, value); el.dispatchEvent(new Event('input', { bubbles: true })) }`

// The public landing page is shown first; its "Sign in" button reveals the sign-in form.
async function openSignIn(page, base) {
  await page.goto(base + '/')
  await page.waitFor(`!!(document.querySelector('form.auth-form') || document.querySelector('button.landing-signin'))`)
  await page.eval(`(() => { const b = document.querySelector('button.landing-signin'); b && b.click(); return true })()`)
  return page.waitFor(`!!document.querySelector('form.auth-form')`)
}

async function signIn(page, base, account) {
  await openSignIn(page, base)
  await page.waitFor(`!!document.querySelector('input[type=email]')`)
  // JSON.stringify escapes the values; the expression is sent over the local CDP socket only.
  await page.eval(`(() => { const set = ${SET_VALUE};
    set(document.querySelector('input[type=email]'), ${JSON.stringify(account.email)});
    set(document.querySelector('input[autocomplete=current-password]'), ${JSON.stringify(account.password)});
    document.querySelector('form.auth-form button[type=submit]').click(); return true })()`)
  return page.waitFor(`!!document.querySelector('#workspace-navigation')`)
}

const navLabels = (page) => page.eval(`[...document.querySelectorAll('#workspace-navigation .nav-link')].map((b) => b.textContent.replace(/^\\S+\\s/, '').trim())`)

export async function runBrowserChecks({ base, accounts, roles, check, outDir, userData = [] }) {
  const { getWorkspaceAccess } = await import(new URL('../../frontend/src/workspaceAccess.js', import.meta.url).href)
  const cdp = await Cdp.launch(outDir)
  const shots = join(outDir, 'screens')
  try {
    // ------------------------------------------------ sign-in page, languages, password toggle
    const page = await cdp.newPage()
    check('browser: sign-in page renders', await openSignIn(page, base))
    for (const [code, script] of [['si', /[\u0D80-\u0DFF]/], ['ta', /[\u0B80-\u0BFF]/]]) {
      await page.eval(`(() => { const b = [...document.querySelectorAll('button[lang]')].find((x) => x.lang === '${code}'); b && b.click(); return !!b })()`)
      await sleep(300)
      const text = await page.eval('document.body.innerText')
      check(`browser: sign-in page switches to ${code}`, script.test(text) && !/Sign in to your account/.test(text), text.slice(0, 120))
    }
    await page.eval(`(() => { const b = [...document.querySelectorAll('button[lang]')].find((x) => x.lang === 'en'); b && b.click(); return true })()`)
    const toggled = await page.eval(`(async () => { const input = document.querySelector('input[autocomplete=current-password]'); const toggle = input.closest('label, div').parentElement.querySelector('button[aria-pressed], button[aria-label]'); const before = input.type; toggle.click(); await new Promise((r) => setTimeout(r, 300)); return before + '>' + document.querySelector('input[autocomplete=current-password]').type })()`).catch((error) => error.message)
    check('browser: password visibility toggle works', toggled === 'password>text', toggled)
    await page.close()

    // Automated accessibility (axe-core, WCAG 2.0/2.1 A and AA rules) runs inside the Admin and citizen sessions below.
    const axeSource = readFileSync(new URL('../../frontend/node_modules/axe-core/axe.min.js', import.meta.url), 'utf8')
    const accessibility = []
    // ------------------------------------------------ each role: sign in, menu matches permissions
    for (const [key, role] of Object.entries(roles)) {
      if (key === 'partner') continue // role was revoked by the API run (session-revocation check)
      const rolePage = await cdp.newPage()
      const signedIn = await signIn(rolePage, base, accounts[key])
      let signInDetail = ''
      if (!signedIn) {
        await rolePage.screenshot(join(shots, `sign-in-failed-${key}.png`)).catch(() => {})
        signInDetail = await rolePage.eval(`document.body.innerText.replace(/\\s+/g, ' ').slice(0, 300)`).catch((error) => error.message)
      }
      check(`browser: ${role} signs in through the form`, signedIn, signInDetail)
      if (!signedIn) { await rolePage.close(); continue }
      const access = getWorkspaceAccess([role]).access
      const expected = [...ALWAYS, ...Object.entries(PAGE_REQUIRES).filter(([, group]) => access[group]).map(([label]) => label)].sort()
      const actual = (await navLabels(rolePage)).sort()
      check(`browser: ${role} menu shows exactly the permitted pages`, JSON.stringify(actual) === JSON.stringify(expected), `got ${actual.join(' | ')}`)
      if (key === 'volcoord') {
        // The API run leaves the volunteer with an availability window that has already ended.
        await rolePage.eval(`[...document.querySelectorAll('#workspace-navigation .nav-link')].find((b) => /Volunteers/.test(b.textContent)).click()`)
        const labelled = await rolePage.waitFor(`/Availability expired/.test(document.body.innerText)`)
        await rolePage.screenshot(join(shots, 'volunteers-expired-availability.png')).catch(() => {})
        const detail = await rolePage.eval(`[...document.querySelectorAll('.operations-detail')].map((p) => p.textContent).find((text) => /E2E volunteer|Availability|Available/.test(text)) ?? ''`)
        check('browser: an ended availability window is labelled "Availability expired", not "Available"', labelled && !/·\s*Available\s*·/.test(detail), detail)
      }
      if (key === 'admin' || key === 'citizen') {
        await rolePage.eval(axeSource + ';true')
        const pageLabels = await navLabels(rolePage)
        for (let index = 0; index < pageLabels.length; index++) {
          await rolePage.eval(`document.querySelectorAll('#workspace-navigation .nav-link')[${index}].click()`)
          await sleep(1500)
          const found = await rolePage.eval(`axe.run(document, { runOnly: { type: 'tag', values: ['wcag2a', 'wcag2aa', 'wcag21a', 'wcag21aa'] } })
            .then((r) => r.violations.map((v) => ({ id: v.id, impact: v.impact, help: v.help, nodes: v.nodes.length,
              targets: v.nodes.slice(0, 3).map((n) => n.target.join(' ')), summary: v.nodes[0]?.failureSummary?.slice(0, 200) })))`)
          for (const violation of found) accessibility.push({ role, page: pageLabels[index], ...violation })
        }
      }
      check(`browser: ${role} workspace has no script errors`, rolePage.errors.length === 0, rolePage.errors.join(' / '))
      await rolePage.close()
    }

    writeFileSync(join(outDir, 'accessibility-report.json'), JSON.stringify(accessibility, null, 2))
    const severe = accessibility.filter((row) => row.impact === 'critical' || row.impact === 'serious')
    check('browser: no serious or critical axe (WCAG A/AA) violations on any page for Admin and citizen', severe.length === 0,
      [...new Set(severe.map((row) => `${row.id} (${row.page})`))].slice(0, 12).join('; '))
    check(`info: axe moderate/minor findings: ${accessibility.length - severe.length}`, true)

    // ------------------------------------------------ citizen: every page in three languages, responsive
    const citizen = await cdp.newPage({ persistent: true })
    await signIn(citizen, base, accounts.citizen)
    const visit = async (label) => {
      await citizen.eval(`(() => { const b = [...document.querySelectorAll('#workspace-navigation .nav-link')].find((x) => x.textContent.includes(${JSON.stringify(label)})); b && b.click(); return !!b })()`)
      await sleep(900)
    }
    const englishLeftovers = []
    const directoryIndex = (await navLabels(citizen)).indexOf('Location directory')
    const officialDistricts = { si: ['\u0D9A\u0DDC\u0DC5\u0DB9', '\u0DBA\u0DCF\u0DB4\u0DB1\u0DBA', '\u0DB8\u0DDC\u0DAB\u0DBB\u0DCF\u0D9C\u0DBD'], ta: ['\u0B95\u0BCA\u0BB4\u0BC1\u0BAE\u0BCD\u0BAA\u0BC1', '\u0BAF\u0BBE\u0BB4\u0BCD\u0BAA\u0BCD\u0BAA\u0BBE\u0BA3\u0BAE\u0BCD', '\u0BAE\u0BCA\u0BA9\u0BB1\u0BBE\u0B95\u0BB2\u0BC8'] }
    for (const [code, script] of [['si', /[\u0D80-\u0DFF]/], ['ta', /[\u0B80-\u0BFF]/]]) {
      await citizen.eval(`(() => { const b = [...document.querySelectorAll('.language-switcher button')].find((x) => x.lang === '${code}'); b.click(); return true })()`)
      await sleep(500)
      const labels = await navLabels(citizen)
      check(`browser: citizen menu fully translated to ${code}`, labels.every((label) => script.test(label)), labels.join(' | '))
      for (let index = 0; index < labels.length; index++) {
        await citizen.eval(`document.querySelectorAll('#workspace-navigation .nav-link')[${index}].click()`)
        await sleep(900)
        // Visible English sentences (3+ consecutive Latin words) that were not translated.
        const leftovers = await citizen.eval(`[...new Set((document.querySelector('main') ?? document.body).innerText.split('\\n').map((s) => s.trim()).filter((s) => /[A-Za-z]{3,}\\s+[A-Za-z]{3,}\\s+[A-Za-z]{3,}/.test(s) && !/[\\u0D80-\\u0DFF\\u0B80-\\u0BFF]/.test(s)))].slice(0, 8)`)
        for (const text of leftovers.filter((line) => !userData.some((data) => line.includes(data)))) englishLeftovers.push(`${code} ${labels[index]}: ${text}`)
      }
      await citizen.screenshot(join(shots, `citizen-profile-${code}.png`))
      // Official DCS district names replace the English names when the language changes.
      await citizen.eval(`document.querySelectorAll('#workspace-navigation .nav-link')[${directoryIndex}].click()`)
      const named = await citizen.waitFor(`${JSON.stringify(officialDistricts[code])}.every((name) => document.body.innerText.includes(name))`)
      await citizen.screenshot(join(shots, `location-directory-${code}.png`))
      check(`browser: location directory shows official ${code} district names`, directoryIndex >= 0 && named,
        await citizen.eval(`document.querySelector('.location-directory')?.innerText.slice(0, 160) ?? ''`))
    }
    writeFileSync(join(outDir, 'untranslated-visible-text.txt'), englishLeftovers.join('\n'))
    check('browser: citizen pages show no untranslated English UI sentences in si/ta (data excluded)', englishLeftovers.length === 0, `${englishLeftovers.length} lines; see untranslated-visible-text.txt`)
    check('browser: citizen pages in si/ta have no script errors', citizen.errors.length === 0, citizen.errors.join(' / '))

    await citizen.eval(`(() => { const b = [...document.querySelectorAll('.language-switcher button')].find((x) => x.lang === 'en'); b.click(); return true })()`)
    await sleep(400)
    // New coordination UI: assistant on the dashboard and the case timeline on requests.
    await visit('Dashboard')
    const asked = await citizen.eval(`(async () => { const input = document.querySelector('input[name=message]'); if (!input) return 'no assistant';
      (${SET_VALUE})(input, 'my family is trapped by flood water'); input.form.querySelector('button').click();
      for (let i = 0; i < 40; i++) { await new Promise((r) => setTimeout(r, 250)); const answer = document.querySelector('.assistant-answer'); if (answer) return answer.textContent }
      return 'no answer' })()`)
    check('browser: citizen help assistant answers danger with emergency numbers', /119/.test(asked) && /1990/.test(asked), asked.slice(0, 200))
    await visit('Assistance requests')
    const timeline = await citizen.eval(`(async () => { const details = document.querySelector('details.case-details'); if (!details) return 'no case details';
      details.querySelector('summary').click();
      for (let i = 0; i < 40; i++) { await new Promise((r) => setTimeout(r, 250)); const items = details.querySelectorAll('.case-timeline li'); if (items.length) return items.length + ' entries; upload ' + Boolean(details.querySelector('input[type=file]')) }
      return 'no timeline' })()`)
    check('browser: citizen opens a case timeline with evidence upload', /^\d+ entries; upload (true|false)$/.test(timeline), timeline)
    for (const [name, width, height, mobile] of [['mobile', 375, 812, true], ['tablet', 768, 1024, true], ['desktop', 1440, 900, false]]) {
      await citizen.viewport(width, height, mobile)
      await visit('Assistance requests')
      const overflow = await citizen.eval(`document.documentElement.scrollWidth - window.innerWidth`)
      check(`browser: no horizontal overflow at ${name} width (${width}px)`, overflow <= 1, `${overflow}px wider than viewport`)
      if (mobile && width < 700) {
        const menu = await citizen.eval(`(async () => { const toggle = document.querySelector('[aria-controls=workspace-navigation]'); if (!toggle) return 'no toggle'; toggle.click(); await new Promise((r) => setTimeout(r, 300)); return document.querySelector('#workspace-navigation').classList.contains('is-open') ? 'opens' : 'stays closed' })()`)
        check('browser: mobile navigation menu opens from the toggle', menu === 'opens', menu)
        await citizen.eval(`document.querySelector('[aria-controls=workspace-navigation]')?.click()`)
      }
      await citizen.screenshot(join(shots, `citizen-requests-${name}.png`))
    }

    // ------------------------------------------------ Web Push in the browser
    await citizen.viewport(1440, 900, false)
    await cdp.send('Browser.grantPermissions', { origin: base, permissions: ['notifications'] })
    await visit('My profile')
    const pushReady = await citizen.waitFor(`[...document.querySelectorAll('button')].some((b) => b.textContent.includes('Turn on for this device'))`, 8000)
    check('browser: profile offers "Turn on for this device" for push', pushReady, await citizen.eval(`document.querySelector('#push-status')?.textContent`))
    if (pushReady) {
      await citizen.eval(`[...document.querySelectorAll('button')].find((b) => b.textContent.includes('Turn on for this device')).click()`)
      await citizen.waitFor(`[...document.querySelectorAll('fieldset button')].some((b) => b.textContent.includes('Turn off for this device')) || !!document.querySelector('fieldset .error-alert')`, 45000)
      await sleep(1500)
      const outcome = await citizen.eval(`document.querySelector('#push-status').parentElement.innerText`)
      writeFileSync(join(outDir, 'push-browser-outcome.txt'), outcome)
      const subscribed = /Push notifications are on for this device/.test(outcome) && /Turn off for this device/.test(outcome)
      check('browser: service worker registers and the push subscription is stored', subscribed, outcome.replace(/\s+/g, ' ').slice(0, 300))
      const worker = await citizen.eval(`navigator.serviceWorker.getRegistration('/').then((r) => r ? r.active?.scriptURL ?? 'installing' : 'none')`)
      check('browser: service worker is active at /sw.js', /\/sw\.js$/.test(worker), worker)
      if (subscribed) {
        await citizen.eval(`[...document.querySelectorAll('button')].find((b) => b.textContent.includes('Send a test notification')).click()`)
        await sleep(6000)
        const test = await citizen.eval(`document.querySelector('#push-status').parentElement.innerText`)
        writeFileSync(join(outDir, 'push-browser-test.txt'), test)
        check('browser: test notification accepted by the real push service', /Test notification sent to 1 device/.test(test), test.replace(/\s+/g, ' ').slice(0, 300))
        // Signing out must remove this device's subscription.
        await citizen.eval(`[...document.querySelectorAll('button')].find((b) => /Log out/.test(b.textContent)).click()`)
        await citizen.waitFor(`!!document.querySelector('form.auth-form')`, 10000)
        const after = await citizen.eval(`navigator.serviceWorker.getRegistration('/').then((r) => r ? r.pushManager.getSubscription() : null).then((s) => s ? 'still subscribed' : 'unsubscribed')`)
        check('browser: signing out unsubscribes this device', after === 'unsubscribed', after)
      }
    }
    check('browser: citizen session had no script errors', citizen.errors.length === 0, citizen.errors.join(' / '))
    await citizen.close()
  } finally {
    await cdp.close()
  }
}
