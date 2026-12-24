// OBE shared page helpers.
// Loaded synchronously in the <head> of _Layout, so these globals exist before any view script runs.
// Moved from the inline <script> of _Layout.cshtml: names, signatures and behaviour are unchanged
// (views call them directly). The only addition is the optional 5th "icon" argument of actionButton.

// OBE-11: antiforgery token for fetch() POST requests (sent as the RequestVerificationToken header).
function getAntiForgeryToken() {
    const input = document.querySelector('#antiForgeryForm input[name="__RequestVerificationToken"]');
    return input ? input.value : '';
}

// Design system: an icon from the Lucide sprite rendered by _Layout (Views/Shared/_IconSprite.cshtml).
// opts: { size: 'sm' | 'md' | 'lg' | 'xl', directional: bool (mirrors in RTL), className }
// Decorative by default (aria-hidden); give the parent control an aria-label instead.
function obeIcon(name, opts = {}) {
    const svgNs = 'http://www.w3.org/2000/svg';
    const svg = document.createElementNS(svgNs, 'svg');
    let cls = 'ui-icon';
    if (opts.size && opts.size !== 'sm') cls += ' ui-icon--' + opts.size;
    if (opts.directional) cls += ' ui-icon--dir';
    if (opts.className) cls += ' ' + opts.className;
    svg.setAttribute('class', cls);
    svg.setAttribute('aria-hidden', 'true');
    svg.setAttribute('focusable', 'false');
    const use = document.createElementNS(svgNs, 'use');
    use.setAttribute('href', '#i-' + name);
    svg.appendChild(use);
    return svg;
}

// OBE-06: safe table-cell builders. Data is written with textContent, never parsed as HTML.
// opts: { spanClass, tdClass, dir, style }
function safeCell(value, opts = {}) {
    const td = document.createElement('td');
    if (opts.tdClass) td.className = opts.tdClass;
    if (opts.dir) td.dir = opts.dir;
    if (opts.style) td.style.cssText = opts.style;
    const text = (value === null || value === undefined) ? '' : String(value);
    if (opts.spanClass) {
        const span = document.createElement('span');
        span.className = opts.spanClass;
        span.textContent = text;
        td.appendChild(span);
    } else {
        td.textContent = text;
    }
    return td;
}

// icon (optional): a sprite icon name. The button then shows only the icon, and "label" becomes its
// accessible name (aria-label); "title" (or the label) is the tooltip. Without an icon the label is the
// visible text, exactly as before.
function actionButton(className, label, title, onClick, icon) {
    const btn = document.createElement('button');
    btn.type = 'button';
    btn.className = className;
    if (icon) {
        btn.appendChild(obeIcon(icon));
        btn.setAttribute('aria-label', label);
        btn.title = title || label;
    } else {
        btn.textContent = label;
        if (title) btn.title = title;
    }
    btn.addEventListener('click', onClick);
    return btn;
}

// Cell holding action buttons; wrapperClass (e.g. 'actions') adds an inner <div>.
function actionsCell(wrapperClass, buttons) {
    const td = document.createElement('td');
    const host = wrapperClass ? document.createElement('div') : td;
    if (wrapperClass) { host.className = wrapperClass; td.appendChild(host); }
    buttons.forEach((b, i) => {
        if (i > 0) host.appendChild(document.createTextNode(' '));
        host.appendChild(b);
    });
    return td;
}

// Design system: interface language (set on <html lang> by _Layout from the language preference).
function uiLang() {
    return (document.documentElement.lang || 'en').toLowerCase().startsWith('ar') ? 'ar' : 'en';
}

// Interface text in the current language: uiText('Save', 'حفظ').
function uiText(english, arabic) {
    return uiLang() === 'ar' ? arabic : english;
}

// A record's name in the interface language, falling back to the other language when it is empty.
function localName(english, arabic) {
    const en = (english || '').trim();
    const ar = (arabic || '').trim();
    return uiLang() === 'ar' ? (ar || en) : (en || ar);
}

// The other-language name (shown as a secondary line), or '' when it is empty or the same.
function otherName(english, arabic) {
    const en = (english || '').trim();
    const ar = (arabic || '').trim();
    const other = uiLang() === 'ar' ? en : ar;
    return other && other !== localName(english, arabic) ? other : '';
}

// Phase 3: a readable message for a failed fetch() response. This is the decision logic of showRequestError,
// unchanged: 401/403 and antiforgery 400s have empty bodies; 5xx bodies may contain technical details, so they
// are not shown. Returns { sessionExpired, message }.
async function getRequestErrorMessage(response) {
    if (response.status === 401) {
        return {
            sessionExpired: true,
            message: 'Your session has expired. Please log in again.\nانتهت الجلسة، يرجى تسجيل الدخول مرة أخرى.'
        };
    }
    let message;
    if (response.status === 403) {
        message = 'You do not have permission to perform this action.\nليس لديك صلاحية لتنفيذ هذا الإجراء.';
    } else if (response.status === 500) {
        // The change may have been saved (e.g. the connection was lost during the commit), so neither outcome is claimed.
        message = uiText('The request outcome could not be confirmed. Reload the page and verify its status before trying again.',
                         'تعذر تأكيد نتيجة الطلب. أعد تحميل الصفحة وتحقق من الحالة قبل المحاولة مجدداً.');
    } else if (response.status >= 500) {
        message = `The server could not complete the request (HTTP ${response.status}). Please try again.`;
    } else {
        let text = '';
        try { text = (await response.text()).trim(); } catch (e) { }
        if (!text || text.startsWith('<')) {
            message = response.status === 400
                ? 'The request was rejected. Please reload the page and try again.'
                : `The request failed (HTTP ${response.status}).`;
        } else {
            message = text;
        }
    }
    return { sessionExpired: false, message };
}

// Session expired (401): tell the user, then go to the login page (same behaviour as before).
async function handleSessionExpired(message) {
    if (window.OBE && OBE.ui && OBE.ui.notice) {
        await OBE.ui.notice({
            title: uiText('Session expired', 'انتهت الجلسة'),
            message: uiText('Your session has expired. Please log in again.', 'انتهت الجلسة، يرجى تسجيل الدخول مرة أخرى.'),
            okLabel: uiText('Sign in', 'تسجيل الدخول')
        });
    } else {
        alert(message);
    }
    window.location.href = '/User/Login';
}

// Phase 3: show a readable message for a failed fetch() response (error notification; alert() as a fallback).
async function showRequestError(response, prefix = 'Error') {
    const result = await getRequestErrorMessage(response);
    if (result.sessionExpired) {
        await handleSessionExpired(result.message);
        return;
    }
    if (window.OBE && OBE.ui && OBE.ui.toast) {
        OBE.ui.toast({ type: 'error', title: prefix, message: result.message });
    } else {
        alert(prefix + ': ' + result.message);
    }
}

// ---------------------------------------------------------------------------------------------
// Design system: shared save / delete flow for the management pages. The requests are the same
// as before (same URLs, FormData keys and antiforgery header); only the feedback changed:
// inline errors in the dialog, a confirmation dialog for deletes and a notification after reload.
// ---------------------------------------------------------------------------------------------
function postForm(url, formData) {
    return fetch(url, {
        method: 'POST',
        headers: { 'RequestVerificationToken': getAntiForgeryToken() },
        body: formData
    });
}

// Shows a failed response inside a dialog (its .ui-alert[data-form-alert]) or as a notification.
async function showRequestErrorIn(container, response, prefix) {
    const result = await getRequestErrorMessage(response);
    if (result.sessionExpired) {
        await handleSessionExpired(result.message);
        return;
    }
    if (container && window.OBE && OBE.form) {
        OBE.form.alert(container, result.message);
    } else {
        await showRequestError(response, prefix);
    }
}

function showConnectionFailed(container) {
    const message = uiText('Connection failed. Check your network and try again.', 'تعذر الاتصال. تحقق من الشبكة وحاول مرة أخرى.');
    if (container && window.OBE && OBE.form) OBE.form.alert(container, message);
    else if (window.OBE && OBE.ui) OBE.ui.toast({ type: 'error', title: uiText('Connection failed', 'تعذر الاتصال'), message });
    else alert('Connection Failed');
}

// POST a create/edit form. On success: notification after the page reloads (the page reloaded before too).
async function saveRecord({ url, formData, dialog, button, successTitle }) {
    if (button) OBE.ui.setBusy(button, true, uiText('Saving…', 'جارٍ الحفظ…'));
    try {
        const response = await postForm(url, formData);
        if (response.ok) {
            OBE.ui.flash({ type: 'success', title: successTitle });
            if (dialog) dialog.removeAttribute('data-ui-dirty');
            window.location.reload();
            return true;
        }
        await showRequestErrorIn(dialog, response, uiText('Could not save', 'تعذر الحفظ'));
    } catch (error) {
        console.error('Error:', error);
        showConnectionFailed(dialog);
    } finally {
        if (button) OBE.ui.setBusy(button, false);
    }
    return false;
}

// Confirm, then POST { id } to a delete endpoint. Server rules (e.g. 409 "still in use") are shown as returned.
async function deleteRecord({ url, id, title, message, successTitle }) {
    const confirmed = await OBE.ui.confirm({
        title,
        message,
        confirmLabel: uiText('Delete', 'حذف'),
        cancelLabel: uiText('Cancel', 'إلغاء'),
        danger: true
    });
    if (!confirmed) return;
    const formData = new FormData();
    formData.append('id', id);
    try {
        const response = await postForm(url, formData);
        if (response.ok) {
            OBE.ui.flash({ type: 'success', title: successTitle });
            window.location.reload();
        } else {
            await showRequestError(response, uiText('Could not delete', 'تعذر الحذف'));
        }
    } catch (error) {
        console.error('Error:', error);
        showConnectionFailed(null);
    }
}

// Table row helpers for the redesigned pages (text only, never HTML).
function codeCell(code) {
    const td = document.createElement('td');
    const span = document.createElement('span');
    span.className = 'ui-code';
    span.textContent = code ?? '';
    td.appendChild(span);
    return td;
}

function nameCell(english, arabic) {
    const td = document.createElement('td');
    const primary = document.createElement('span');
    primary.className = 'ui-cell-primary';
    primary.dir = 'auto';
    primary.textContent = localName(english, arabic);
    td.appendChild(primary);
    const other = otherName(english, arabic);
    if (other) {
        const secondary = document.createElement('span');
        secondary.className = 'ui-cell-secondary';
        secondary.dir = 'auto';
        secondary.textContent = other;
        td.appendChild(secondary);
    }
    return td;
}

function textCell(text, className) {
    const td = document.createElement('td');
    if (className) td.className = className;
    if (text === null || text === undefined || text === '') {
        const dash = document.createElement('span');
        dash.className = 'ui-dash';
        dash.textContent = '—';
        td.appendChild(dash);
    } else {
        td.textContent = text;
    }
    return td;
}

function badge(text, variant) {
    const span = document.createElement('span');
    span.className = 'ui-badge ui-badge--' + (variant || 'neutral');
    span.textContent = text;
    return span;
}

// Data grid: a record code as plain monospace text (read left to right in both directions).
function gridCodeCell(code) {
    const td = document.createElement('td');
    const span = document.createElement('span');
    span.className = 'ui-datagrid__code';
    span.textContent = code ?? '';
    td.appendChild(span);
    return td;
}

// Data grid: a status as text with a small dot (tone: neutral, accent, warning). The text carries the meaning.
function statusLabel(text, tone) {
    const span = document.createElement('span');
    span.className = 'ui-status ui-status--' + (tone || 'neutral');
    const dot = document.createElement('span');
    dot.className = 'ui-status__dot';
    dot.setAttribute('aria-hidden', 'true');
    span.append(dot, document.createTextNode(text));
    return span;
}

// Edit / delete icon buttons in a row (accessible names include the record).
function rowActions(items) {
    const td = document.createElement('td');
    td.className = 'ui-table__actions';
    const inner = document.createElement('div');
    inner.className = 'ui-table__actions-inner';
    items.forEach(item => {
        const btn = document.createElement('button');
        btn.type = 'button';
        // item.text shows a visible label next to the icon (for actions whose icon alone is ambiguous).
        btn.className = 'ui-btn ' + (item.text ? 'ui-btn--sm ui-btn--secondary' : 'ui-btn--icon ui-btn--ghost') + (item.danger ? ' ui-btn--danger-ghost' : '');
        if (item.separated) btn.classList.add('ui-table__action--separated');
        btn.setAttribute('aria-label', item.label);
        // item.tooltip: accessible CSS tooltip (hover and keyboard focus) instead of the native title.
        if (item.tooltip) btn.dataset.tooltip = item.tooltip;
        else if (!item.text) btn.title = item.title || item.label;
        btn.appendChild(obeIcon(item.icon));
        if (item.text) {
            const span = document.createElement('span');
            span.textContent = item.text;
            btn.appendChild(span);
        }
        btn.addEventListener('click', item.onClick);
        inner.appendChild(btn);
    });
    td.appendChild(inner);
    return td;
}

// English singular/plural for counts ("1 course", "2 courses"). Arabic text uses the counted noun form.
function enPlural(n, one, many) {
    return n === 1 ? one : many;
}
