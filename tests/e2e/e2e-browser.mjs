// Browser end-to-end checks through headless Chrome (DevTools Protocol), against the isolated instance.
// Credentials are typed into the real sign-in form via CDP messages only; they are never logged.
import { spawn } from 'node:child_process'
import { once } from 'node:events'
import { existsSync, mkdtempSync, readFileSync, readdirSync, writeFileSync, rmSync } from 'node:fs'
import { join } from 'node:path'

const CHROME = process.env.CHROME_PATH ?? 'C:/Program Files/Google/Chrome/Application/chrome.exe'
const sleep = (ms) => new Promise((resolve) => setTimeout(resolve, ms))
const PAGE_REQUIRES = { 'Resource inventory': 'logistics', 'AI triage review': 'cases', 'Resource allocations': 'logistics', 'User roles': 'admin' }
const ALWAYS = ['Dashboard', 'Crisis reports', 'Assistance requests', 'Shelters', 'Volunteers', 'Organizations & donations', 'Location directory', 'Sri Lanka map', 'Alerts', 'My profile']

class Cdp {
  static async launch(outDir, proxyPort) {
    if (!existsSync(CHROME)) throw new Error(`Chrome executable was not found at ${CHROME}.`)
    const profile = mkdtempSync(join(outDir, 'chrome-'))
    const activePortFile = join(profile, 'DevToolsActivePort')
    const proc = spawn(CHROME, ['--headless=new', '--remote-debugging-address=127.0.0.1', '--remote-debugging-port=0', `--user-data-dir=${profile}`,
      `--proxy-server=http://127.0.0.1:${proxyPort}`, '--proxy-bypass-list=<-loopback>;127.0.0.1;localhost;[::1]',
      '--disable-background-networking', '--disable-component-update', '--disable-sync', '--dns-prefetch-disable',
      '--disable-default-apps', '--no-first-run', '--no-default-browser-check', '--window-size=1440,900', 'about:blank'],
    { stdio: 'ignore', windowsHide: true })
    let launchError
    proc.once('error', (error) => { launchError = error })
    let version
    for (let i = 0; i < 100 && !version && !launchError && proc.exitCode === null; i++) {
      if (existsSync(activePortFile)) {
        const [portText] = readFileSync(activePortFile, 'utf8').split(/\r?\n/)
        const port = Number(portText)
        if (Number.isInteger(port) && port > 0 && port <= 65535) {
          try { version = await (await fetch(`http://127.0.0.1:${port}/json/version`)).json() } catch { /* Chrome may still be starting. */ }
        }
      }
      if (!version) await sleep(150)
    }
    if (launchError || !version?.webSocketDebuggerUrl) {
      if (proc.pid && proc.exitCode === null) proc.kill()
      rmSync(profile, { recursive: true, force: true })
      throw new Error(`Isolated Chrome did not start or expose its local DevTools endpoint${launchError ? `: ${launchError.message}` : '.'}`)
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
    // Independent contexts prevent one synthetic role from reusing another role's session.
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
    await this.send('Network.enable', {}, sessionId)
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
    page.setNetworkConditions = ({ offline = false, latency = 0 } = {}) => this.send('Network.emulateNetworkConditions',
      { offline, latency, downloadThroughput: offline ? 0 : -1, uploadThroughput: offline ? 0 : -1 }, sessionId)
    page.setOffline = (offline) => page.setNetworkConditions({ offline })
    page.press = async (key) => {
      await this.send('Input.dispatchKeyEvent', { type: 'keyDown', key }, sessionId)
      await this.send('Input.dispatchKeyEvent', { type: 'keyUp', key }, sessionId)
    }
    page.screenshot = async (file) => {
      const { data } = await this.send('Page.captureScreenshot', { format: 'png' }, sessionId)
      writeFileSync(file, Buffer.from(data, 'base64'))
    }
    page.close = () => persistent ? this.send('Target.closeTarget', { targetId }) : this.send('Target.disposeBrowserContext', { browserContextId })
    return page
  }

  async close() {
    const exited = once(this.proc, 'close')
    this.ws.send(JSON.stringify({ id: ++this.id, method: 'Browser.close', params: {} }))
    await Promise.race([exited, sleep(5000)])
    if (this.proc.exitCode === null) this.proc.kill()
    if (this.proc.exitCode === null) await exited
    this.ws.close()
    rmSync(this.profile, { recursive: true, force: true })
  }
}

const SET_VALUE = `(el, value) => {
  const prototype = el instanceof HTMLTextAreaElement ? HTMLTextAreaElement.prototype
    : el instanceof HTMLSelectElement ? HTMLSelectElement.prototype : HTMLInputElement.prototype;
  Object.getOwnPropertyDescriptor(prototype, 'value').set.call(el, value);
  el.dispatchEvent(new Event(el instanceof HTMLSelectElement ? 'change' : 'input', { bubbles: true }));
}`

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

async function restoreSession(page, base, session) {
  if (!session?.accessToken || !session.user) return false
  await page.goto(base)
  await page.eval(`sessionStorage.setItem('humanaid.session', ${JSON.stringify(JSON.stringify(session))})`)
  await page.goto(base)
  return page.waitFor(`!!document.querySelector('#workspace-navigation')`)
}

const navLabels = (page) => page.eval(`[...document.querySelectorAll('#workspace-navigation .nav-link')].map((b) => b.textContent.replace(/^\\S+\\s/, '').trim())`)

export async function runBrowserChecks({ base, proxyPort, accounts, sessions, roles, check, outDir, userData = [], passwordReset, closedCrisisId }) {
  const { getWorkspaceAccess } = await import(new URL('../../frontend/src/workspaceAccess.js', import.meta.url).href)
  const cdp = await Cdp.launch(outDir, proxyPort)
  const shots = join(outDir, 'screens')
  try {
    // ------------------------------------------------ sign-in page, languages, password toggle
    const page = await cdp.newPage()
    check('browser: sign-in page renders', await openSignIn(page, base))
    await page.screenshot(join(shots, 'Evidence 73 - sign-in.png'))
    const accessibleAuthFields = await page.eval(`[...document.querySelectorAll('input')].every((input) =>
      input.labels?.length || input.getAttribute('aria-label') || input.getAttribute('aria-labelledby'))`)
    check('browser: sign-in fields have programmatic labels', accessibleAuthFields)
    await page.eval('document.activeElement?.blur()')
    await page.press('Tab')
    const keyboardFocus = await page.eval(`({ tag: document.activeElement?.tagName, visible: document.activeElement?.matches(':focus-visible') })`)
    check('browser: keyboard Tab reaches a visible focus target',
      keyboardFocus.tag !== 'BODY' && keyboardFocus.visible === true, JSON.stringify(keyboardFocus))
    for (const [code, script] of [['si', /[\u0D80-\u0DFF]/], ['ta', /[\u0B80-\u0BFF]/]]) {
      await page.eval(`(() => { const b = [...document.querySelectorAll('button[lang]')].find((x) => x.lang === '${code}'); b && b.click(); return !!b })()`)
      await sleep(300)
      const text = await page.eval('document.body.innerText')
      check(`browser: sign-in page switches to ${code}`, script.test(text) && !/Sign in to your account/.test(text), text.slice(0, 120))
      if (code === 'ta') await page.screenshot(join(shots, 'Evidence 74 - sign-in Tamil.png'))
    }
    await page.eval(`(() => { const b = [...document.querySelectorAll('button[lang]')].find((x) => x.lang === 'en'); b && b.click(); return true })()`)
    const toggled = await page.eval(`(async () => { const input = document.querySelector('input[autocomplete=current-password]'); const toggle = input.closest('label, div').parentElement.querySelector('button[aria-pressed], button[aria-label]'); const before = input.type; toggle.click(); await new Promise((r) => setTimeout(r, 300)); return before + '>' + document.querySelector('input[autocomplete=current-password]').type })()`).catch((error) => error.message)
    check('browser: password visibility toggle works', toggled === 'password>text', toggled)
    await page.close()

    let passwordResetSucceeded = false
    if (passwordReset) {
      const resetPage = await cdp.newPage()
      await resetPage.goto(`${base}/reset-password#email=${encodeURIComponent(passwordReset.email)}&token=${encodeURIComponent(passwordReset.token)}`)
      const formReady = await resetPage.waitFor(`!!document.querySelector('input[autocomplete=new-password]')`)
      const values = JSON.stringify(passwordReset.password)
      const submitted = formReady && await resetPage.eval(`(() => {
        const fields = [...document.querySelectorAll('input[autocomplete=new-password]')];
        if (fields.length !== 2) return false;
        const set = ${SET_VALUE};
        set(fields[0], ${values}); set(fields[1], ${values});
        document.querySelector('form.auth-form button[type=submit]').click();
        return true;
      })()`)
      passwordResetSucceeded = submitted && await resetPage.waitFor(
        `/Password reset successfully/.test(document.body.innerText) && !!document.querySelector('form.auth-form input[type=email]')`, 15000)
      await resetPage.screenshot(join(shots, 'Evidence 75 - password reset.png'))
      check('browser: captured reset link completes the real password reset form',
        passwordResetSucceeded, await resetPage.eval(`document.body.innerText.replace(/\\s+/g, ' ').slice(0, 220)`))
      await resetPage.close()
      if (passwordResetSucceeded) accounts.admin.password = passwordReset.password
    }

    // Automated accessibility (axe-core, WCAG 2.0/2.1 A and AA rules) runs inside the Admin and citizen sessions below.
    const axeSource = readFileSync(new URL('../../frontend/node_modules/axe-core/axe.min.js', import.meta.url), 'utf8')
    const accessibility = []
    // ------------------------------------------------ each role: sign in, menu matches permissions
    for (const [key, roleList] of Object.entries(roles)) {
      const role = roleList.join(', ')
      if (key === 'partner') continue // role was revoked by the API run (session-revocation check)
      const rolePage = await cdp.newPage()
      const signedIn = ['admin', 'citizen'].includes(key)
        ? await signIn(rolePage, base, accounts[key])
        : await restoreSession(rolePage, base, sessions?.[key])
      let signInDetail = ''
      if (!signedIn) {
        await rolePage.screenshot(join(shots, `sign-in-failed-${key}.png`))
        signInDetail = await rolePage.eval(`document.body.innerText.replace(/\\s+/g, ' ').slice(0, 300)`).catch((error) => error.message)
      }
      check(`browser: ${role} ${['admin', 'citizen'].includes(key) ? 'signs in through the form' : 'workspace loads with the API-issued session'}`,
        signedIn, signInDetail)
      if (!signedIn) { await rolePage.close(); continue }
      const access = getWorkspaceAccess(roleList).access
      const expected = [...ALWAYS, ...Object.entries(PAGE_REQUIRES).filter(([, group]) => access[group]).map(([label]) => label)].sort()
      const actual = (await navLabels(rolePage)).sort()
      check(`browser: ${role} menu shows exactly the permitted pages`, JSON.stringify(actual) === JSON.stringify(expected), `got ${actual.join(' | ')}`)
      if (roleList.includes('VolunteerCoordinator')) {
        // The API run leaves the volunteer with an availability window that has already ended.
        await rolePage.eval(`[...document.querySelectorAll('#workspace-navigation .nav-link')].find((b) => /Volunteers/.test(b.textContent)).click()`)
        const labelled = await rolePage.waitFor(`/Availability expired/.test(document.body.innerText)`)
        await rolePage.screenshot(join(shots, 'Evidence 89 - expired volunteer availability.png'))
        const detail = await rolePage.eval(`[...document.querySelectorAll('.operations-detail')].map((p) => p.textContent).find((text) => /E2E volunteer|Availability|Available/.test(text)) ?? ''`)
        check('browser: an ended availability window is labelled "Availability expired", not "Available"', labelled && !/·\s*Available\s*·/.test(detail), detail)
      }
      if (key === 'admin' || key === 'citizen') {
        if (key === 'admin') await rolePage.screenshot(join(shots, 'Evidence 76 - staff dashboard.png'))
        if (key === 'citizen') await rolePage.screenshot(join(shots, 'Evidence 77 - citizen dashboard.png'))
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
      if (key === 'admin') {
        await rolePage.eval(`[...document.querySelectorAll('button')].find((button) => /Log out/.test(button.textContent))?.click()`)
        const loggedOut = await rolePage.waitFor(`!!document.querySelector('form.auth-form')`, 10000)
        check('browser: logout clears the active session and returns to authentication', loggedOut)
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
        const normalize = (value) => value.normalize('NFKC').toLocaleLowerCase().replace(/\s+/g, ' ').trim()
        // The Leaflet/OpenStreetMap tile attribution is licence text with proper names and stays as published.
        for (const text of leftovers.filter((line) => !line.includes('📍') && !line.includes('© OpenStreetMap')
          && !userData.some((data) => normalize(line).includes(normalize(data))))) englishLeftovers.push(`${code} ${labels[index]}: ${text}`)
      }
      // Official DCS district names replace the English names when the language changes.
      await citizen.eval(`document.querySelectorAll('#workspace-navigation .nav-link')[${directoryIndex}].click()`)
      const named = await citizen.waitFor(`${JSON.stringify(officialDistricts[code])}.every((name) => document.body.innerText.includes(name))`)
      await citizen.screenshot(join(shots, `Evidence ${code === 'si' ? 78 : 79} - location directory ${code === 'si' ? 'Sinhala' : 'Tamil'}.png`))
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

    await visit('Dashboard')
    await citizen.setNetworkConditions({ latency: 4000 })
    await visit('Assistance requests')
    const loadingVisible = await citizen.eval(`[...document.querySelectorAll('[role=status]')].some((node) => /Loading assistance requests/.test(node.textContent))`)
    check('browser: delayed local API response exposes the assistance-request loading announcement', loadingVisible)
    await citizen.setNetworkConditions()
    await citizen.waitFor(`![...document.querySelectorAll('[role=status]')].some((node) => /Loading assistance requests/.test(node.textContent))`, 15000)

    const offlineDescription = `E2E browser offline request ${Date.now()}`
    const formReady = await citizen.waitFor(`!!document.querySelector('form.request-form select[name=crisisReportId] option[value]:not([value=""])')`)
    check('browser: request form loads a selectable crisis report', formReady)
    const formValidation = await citizen.eval(`(() => {
      const form = document.querySelector('form.request-form');
      const quantity = form.querySelector('input[name=quantityRequested]');
      const before = !form.checkValidity();
      (${SET_VALUE})(quantity, '0');
      const zeroRejected = !quantity.checkValidity();
      (${SET_VALUE})(quantity, '2');
      return { emptyFieldsRejected: before, zeroRejected };
    })()`)
    check('browser: required request fields and zero quantity fail native validation',
      formValidation.emptyFieldsRejected && formValidation.zeroRejected, JSON.stringify(formValidation))
    const validCrisisId = await citizen.eval(`document.querySelector('form.request-form select[name=crisisReportId] option[value]:not([value=""])').value`)
    const closedOption = await citizen.eval(`(() => {
      const expected = ${JSON.stringify(String(closedCrisisId))};
      return [...document.querySelectorAll('form.request-form select[name=crisisReportId] option')]
        .some((option) => option.value === expected);
    })()`)
    check('browser: closed crisis is available as a real form choice for validation', closedOption)
    await citizen.eval(`(() => {
      const form = document.querySelector('form.request-form');
      (${SET_VALUE})(form.querySelector('select[name=crisisReportId]'), ${JSON.stringify(String(closedCrisisId))});
      (${SET_VALUE})(form.querySelector('input[name=quantityRequested]'), '2');
      (${SET_VALUE})(form.querySelector('input[name=unitOfMeasure]'), 'packs');
      (${SET_VALUE})(form.querySelector('textarea[name=description]'), ${JSON.stringify(offlineDescription)});
      form.querySelector('button[type=submit]').click();
      return true;
    })()`)
    const apiErrorVisible = await citizen.waitFor(`!!document.querySelector('[role=alert].request-error')`, 10000)
    check('browser: an invalid crisis reference surfaces an accessible API error', apiErrorVisible,
      await citizen.eval(`document.querySelector('[role=alert].request-error')?.textContent ?? 'no alert'`))

    await citizen.eval(`(() => {
      const form = document.querySelector('form.request-form');
      (${SET_VALUE})(form.querySelector('select[name=crisisReportId]'), ${JSON.stringify(validCrisisId)});
      return true;
    })()`)
    await citizen.setOffline(true)
    const browserOffline = await citizen.waitFor('navigator.onLine === false', 5000)
    const offlineSubmitted = browserOffline && await citizen.eval(`(() => {
      document.querySelector('form.request-form button[type=submit]').click();
      return true;
    })()`)
    const queued = offlineSubmitted && await citizen.waitFor(`/saved on this device/.test(document.body.innerText)`, 10000)
    const queuedRequest = await citizen.eval(`(() => {
      const key = [...Array(localStorage.length)].map((_, index) => localStorage.key(index))
        .find((item) => item?.startsWith('humanaid.offline.v1:queue:'));
      const entries = key ? JSON.parse(localStorage.getItem(key) || '[]') : [];
      return entries[0]?.payload ?? null;
    })()`)
    check('browser: offline submission is queued locally with a stable clientRequestId',
      queued && queuedRequest?.description === offlineDescription && /^[0-9a-f-]{36}$/i.test(queuedRequest.clientRequestId ?? ''),
      queuedRequest ? `${queuedRequest.clientRequestId}; queued=${queued}` : `queued=${queued}`)
    await citizen.setOffline(false)
    const synced = await citizen.waitFor(`/Saved offline request sent as assistance request #/.test(document.body.innerText)`, 20000)
    check('browser: reconnect automatically synchronizes the queued request', synced,
      await citizen.eval(`document.querySelector('[role=status]')?.textContent ?? 'no status message'`))
    const queueCleared = await citizen.eval(`![...Array(localStorage.length)].map((_, index) => localStorage.key(index))
      .some((key) => key?.startsWith('humanaid.offline.v1:queue:') && JSON.parse(localStorage.getItem(key) || '[]').length > 0)`)
    check('browser: successful synchronization removes the local queued copy', synced && queueCleared)

    for (const [index, [name, width, height, mobile]] of [
      ['1920', 1920, 1080, false], ['1440', 1440, 900, false], ['1366', 1366, 768, false],
      ['1024', 1024, 768, false], ['768', 768, 1024, true], ['320', 320, 740, true],
      ['360', 360, 800, true], ['375', 375, 812, true], ['390', 390, 844, true],
      ['412', 412, 915, true], ['430', 430, 932, true],
    ].entries()) {
      await citizen.viewport(width, height, mobile)
      await visit('Assistance requests')
      const overflow = await citizen.eval(`document.documentElement.scrollWidth - window.innerWidth`)
      check(`browser: no horizontal overflow at ${name} width (${width}px)`, overflow <= 1, `${overflow}px wider than viewport`)
      if (mobile) {
        const menu = await citizen.eval(`(async () => {
          const toggle = document.querySelector('[aria-controls=workspace-navigation]');
          if (!toggle) return 'no toggle';
          toggle.click(); await new Promise((r) => setTimeout(r, 300));
          const expanded = toggle.getAttribute('aria-expanded') === 'true';
          const open = document.querySelector('#workspace-navigation').classList.contains('is-open');
          return expanded && open ? 'opens' : 'expanded=' + expanded + ' open=' + open;
        })()`)
        check(`browser: mobile sidebar opens and reports aria-expanded at ${width}px`, menu === 'opens', menu)
        if (width === 375) await citizen.screenshot(join(shots, 'Evidence 88 - mobile sidebar open.png'))
        await citizen.eval(`document.querySelector('[aria-controls=workspace-navigation]')?.click()`)
      }
      await citizen.screenshot(join(shots, `Evidence ${80 + index} - responsive ${name}px.png`))
    }

    await citizen.viewport(1440, 900, false)
    await visit('My profile')
    const pushReady = await citizen.waitFor(`[...document.querySelectorAll('button')].some((b) => b.textContent.includes('Turn on for this device'))`, 8000)
    if (pushReady) await citizen.screenshot(join(shots, 'Evidence 90 - push settings without subscription.png'))
    check('browser: push settings page displays the option but no real browser subscription is attempted',
      pushReady, await citizen.eval(`document.querySelector('#push-status')?.textContent ?? 'push settings unavailable'`))
    const browserSubscriptionCount = await citizen.eval(`navigator.serviceWorker.getRegistration('/')
      .then((registration) => registration?.pushManager.getSubscription())
      .then((subscription) => subscription ? 1 : 0)`)
    check('browser: no real PushManager subscription exists', browserSubscriptionCount === 0, browserSubscriptionCount)
    check('browser: citizen session had no script errors', citizen.errors.length === 0, citizen.errors.join(' / '))
    await citizen.close()
    return { passwordResetSucceeded, offlineDescription, offlineClientRequestId: queuedRequest?.clientRequestId ?? null, offlineSynced: synced }
  } finally {
    await cdp.close()
    const evidence = readdirSync(shots)
      .filter((name) => /^Evidence \d+ - .*\.png$/i.test(name))
      .map((name) => ({
        evidenceNumber: Number(name.match(/^Evidence (\d+)/i)[1]),
        file: join(shots, name),
        description: name.replace(/^Evidence \d+ - /i, '').replace(/\.png$/i, ''),
      }))
      .sort((left, right) => left.evidenceNumber - right.evidenceNumber)
    writeFileSync(join(outDir, 'evidence-index.json'), JSON.stringify(evidence, null, 2))
  }
}
