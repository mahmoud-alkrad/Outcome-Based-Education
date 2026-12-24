// OBE design system — interactive components (window.OBE.ui) and the application shell (window.OBE.shell).
// No dependencies. Loaded with "defer" by _Layout, after site.js (which provides obeIcon).
// Every element is built with DOM APIs and textContent: data is never parsed as HTML (OBE-06).
(function () {
    'use strict';

    const OBE = window.OBE = window.OBE || {};

    // ------------------------------------------------------------------ strings (interface language)
    const STRINGS = {
        en: {
            close: 'Close', cancel: 'Cancel', confirm: 'Confirm', ok: 'OK', delete: 'Delete',
            previous: 'Previous page', next: 'Next page', page: 'Page', pagination: 'Pagination',
            showing: (from, to, total) => `Showing ${from}–${to} of ${total}`,
            none: 'No results', chooseFromList: 'Choose a result from the list.', loading: 'Loading…', notifications: 'Notifications',
            discardTitle: 'Discard changes?', discardText: 'You have unsaved changes in this form.',
            discard: 'Discard', keepEditing: 'Keep editing', sortBy: 'Sort by',
            required: 'This field is required.', error: 'Error'
        },
        ar: {
            close: 'إغلاق', cancel: 'إلغاء', confirm: 'تأكيد', ok: 'موافق', delete: 'حذف',
            previous: 'الصفحة السابقة', next: 'الصفحة التالية', page: 'صفحة', pagination: 'التنقل بين الصفحات',
            showing: (from, to, total) => `عرض ${from}–${to} من ${total}`,
            none: 'لا توجد نتائج', chooseFromList: 'اختر نتيجة من القائمة.', loading: 'جارٍ التحميل…', notifications: 'الإشعارات',
            discardTitle: 'تجاهل التغييرات؟', discardText: 'لديك تغييرات غير محفوظة في هذا النموذج.',
            discard: 'تجاهل', keepEditing: 'متابعة التعديل', sortBy: 'ترتيب حسب',
            required: 'هذا الحقل مطلوب.', error: 'خطأ'
        }
    };

    function lang() {
        return (document.documentElement.lang || 'en').toLowerCase().startsWith('ar') ? 'ar' : 'en';
    }
    function t(key) {
        return STRINGS[lang()][key];
    }

    function el(tag, className, text) {
        const node = document.createElement(tag);
        if (className) node.className = className;
        if (text !== undefined && text !== null) node.textContent = String(text);
        return node;
    }

    function icon(name, opts) {
        return window.obeIcon(name, opts);
    }

    // Server messages are often "English text. / النص العربي." Show the part in the interface language
    // when the string splits cleanly into a Latin half and an Arabic half; otherwise return it unchanged.
    function messageFor(text) {
        if (typeof text !== 'string') return text;
        const arabic = /[؀-ۿ]/;
        for (const separator of [' / ', '\n']) {
            const idx = text.lastIndexOf(separator);
            if (idx <= 0) continue;
            const first = text.slice(0, idx).trim();
            const second = text.slice(idx + separator.length).trim();
            if (!first || !second || arabic.test(first) || !arabic.test(second)) continue;
            return lang() === 'ar' ? second : first;
        }
        return text;
    }

    // ------------------------------------------------------------------ toasts (notifications)
    let toastRegion = null;
    function getToastRegion() {
        if (toastRegion && document.body.contains(toastRegion)) return toastRegion;
        toastRegion = document.getElementById('ui-toast-region');
        if (!toastRegion) {
            toastRegion = el('div', 'ui-toast-region');
            toastRegion.id = 'ui-toast-region';
            document.body.appendChild(toastRegion);
        }
        toastRegion.setAttribute('aria-label', t('notifications'));
        return toastRegion;
    }

    const TOAST_ICONS = { success: 'circle-check', info: 'info', warning: 'triangle-alert', error: 'circle-x' };

    // OBE.ui.toast({ type: 'success'|'info'|'warning'|'error', title, message, timeout })
    // Errors stay until dismissed; others close after 5 s (paused while hovered or focused).
    function toast(options) {
        const opts = Object.assign({ type: 'info', title: '', message: '', timeout: null }, options || {});
        const type = TOAST_ICONS[opts.type] ? opts.type : 'info';
        const node = el('div', 'ui-toast ui-toast--' + type);
        node.setAttribute('role', type === 'error' ? 'alert' : 'status');
        node.appendChild(icon(TOAST_ICONS[type]));

        const body = el('div', 'ui-toast__body');
        if (opts.title) body.appendChild(el('div', 'ui-toast__title', opts.title));
        if (opts.message) body.appendChild(el('div', 'ui-toast__message', messageFor(opts.message)));
        node.appendChild(body);

        const close = el('button', 'ui-btn ui-btn--icon ui-btn--ghost ui-toast__close');
        close.type = 'button';
        close.setAttribute('aria-label', t('close'));
        close.title = t('close');
        close.appendChild(icon('x'));
        node.appendChild(close);

        let timer = null;
        const remove = () => {
            clearTimeout(timer);
            node.classList.add('is-leaving');
            setTimeout(() => node.remove(), 200);
        };
        close.addEventListener('click', remove);

        const timeout = opts.timeout !== null ? opts.timeout : (type === 'error' ? 0 : 5000);
        const start = () => { if (timeout > 0) timer = setTimeout(remove, timeout); };
        node.addEventListener('mouseenter', () => clearTimeout(timer));
        node.addEventListener('mouseleave', start);
        node.addEventListener('focusin', () => clearTimeout(timer));
        node.addEventListener('focusout', start);

        getToastRegion().appendChild(node);
        start();
        return { close: remove, element: node };
    }

    // ------------------------------------------------------------------ dialogs (native <dialog>)
    function resolve(target) {
        return typeof target === 'string' ? document.getElementById(target) : target;
    }

    function formIsDirty(dialog) {
        return dialog.dataset.uiDirty === 'true';
    }

    // OBE.ui.openDialog(idOrElement, { initialFocus }) — remembers the trigger and returns focus to it on close.
    function openDialog(target, opts) {
        const dialog = resolve(target);
        if (!dialog || dialog.open) return dialog;
        dialog._uiReturnFocus = document.activeElement;
        dialog.dataset.uiDirty = 'false';
        if (typeof dialog.showModal === 'function') {
            dialog.showModal();
        } else {
            dialog.setAttribute('open', '');
        }
        const focusTarget = (opts && opts.initialFocus && dialog.querySelector(opts.initialFocus))
            || dialog.querySelector('[autofocus]')
            || dialog.querySelector('input:not([type="hidden"]):not([disabled]), select:not([disabled]), textarea:not([disabled])')
            || dialog.querySelector('.ui-dialog__footer button, button');
        if (focusTarget) focusTarget.focus();
        return dialog;
    }

    function closeDialog(target, returnValue) {
        const dialog = resolve(target);
        if (!dialog) return;
        if (dialog.open) {
            if (typeof dialog.close === 'function') dialog.close(returnValue);
            else dialog.removeAttribute('open');
        }
    }

    // Close with the unsaved-changes guard (used by Esc, the backdrop and [data-ui-dialog-close]).
    async function requestClose(dialog) {
        if (dialog.hasAttribute('data-ui-dirty-guard') && formIsDirty(dialog)) {
            const discard = await confirmDialog({
                title: t('discardTitle'), message: t('discardText'),
                confirmLabel: t('discard'), cancelLabel: t('keepEditing'), danger: true
            });
            if (!discard) return;
        }
        closeDialog(dialog);
    }

    function wireDialog(dialog) {
        if (dialog._uiWired) return;
        dialog._uiWired = true;
        dialog.addEventListener('cancel', (e) => {   // Esc
            if (dialog.hasAttribute('data-ui-dirty-guard') && formIsDirty(dialog)) {
                e.preventDefault();
                requestClose(dialog);
            }
        });
        dialog.addEventListener('click', (e) => {    // click on the backdrop (outside the dialog box)
            if (e.target !== dialog) return;
            const r = dialog.getBoundingClientRect();
            const inside = e.clientX >= r.left && e.clientX <= r.right && e.clientY >= r.top && e.clientY <= r.bottom;
            if (!inside && !dialog.hasAttribute('data-ui-static')) requestClose(dialog);
        });
        dialog.addEventListener('input', () => { dialog.dataset.uiDirty = 'true'; });
        dialog.addEventListener('close', () => {
            const back = dialog._uiReturnFocus;
            dialog._uiReturnFocus = null;
            if (back && typeof back.focus === 'function' && document.contains(back)) back.focus();
        });
    }

    // OBE.ui.confirm({ title, message, confirmLabel, cancelLabel, danger }) → Promise<boolean>
    // Accessible replacement for window.confirm(). Initial focus is on Cancel for destructive actions.
    function confirmDialog(options) {
        const opts = Object.assign({ title: t('confirm'), message: '', confirmLabel: t('confirm'), cancelLabel: t('cancel'), danger: false }, options || {});
        return new Promise((resolvePromise) => {
            const dialog = el('dialog', 'ui-dialog ui-dialog--sm');
            const titleId = 'ui-confirm-title-' + Date.now();
            dialog.setAttribute('aria-labelledby', titleId);
            if (opts.message) dialog.setAttribute('aria-describedby', titleId + '-msg');

            const header = el('div', 'ui-dialog__header');
            const h = el('h2', 'ui-dialog__title', opts.title);
            h.id = titleId;
            header.appendChild(h);
            dialog.appendChild(header);

            if (opts.message) {
                const body = el('div', 'ui-dialog__body');
                const p = el('p', null, messageFor(opts.message));
                p.id = titleId + '-msg';
                body.appendChild(p);
                dialog.appendChild(body);
            }

            const footer = el('div', 'ui-dialog__footer');
            const cancel = el('button', 'ui-btn ui-btn--secondary', opts.cancelLabel);
            cancel.type = 'button';
            const ok = el('button', 'ui-btn ' + (opts.danger ? 'ui-btn--danger' : 'ui-btn--primary'), opts.confirmLabel);
            ok.type = 'button';
            footer.append(cancel, ok);
            dialog.appendChild(footer);

            let result = false;
            cancel.addEventListener('click', () => { result = false; closeDialog(dialog); });
            ok.addEventListener('click', () => { result = true; closeDialog(dialog); });
            dialog.addEventListener('close', () => {
                dialog.remove();
                resolvePromise(result);
            });

            document.body.appendChild(dialog);
            wireDialog(dialog);
            openDialog(dialog);
            (opts.danger ? cancel : ok).focus();
        });
    }

    // ------------------------------------------------------------------ busy buttons
    // OBE.ui.setBusy(button, true, 'Saving…') disables the button and shows a spinner; setBusy(button, false) restores it.
    function setBusy(button, busy, busyLabel) {
        if (!button) return;
        if (busy) {
            if (button.getAttribute('aria-busy') === 'true') return;
            button._uiOriginal = Array.from(button.childNodes).map(n => n.cloneNode(true));
            button._uiWasDisabled = button.disabled;
            button.style.minWidth = button.offsetWidth + 'px';
            button.setAttribute('aria-busy', 'true');
            button.disabled = true;
            const spinner = el('span', 'ui-spinner');
            spinner.setAttribute('aria-hidden', 'true');
            button.replaceChildren(spinner, document.createTextNode(busyLabel || button.textContent.trim()));
        } else {
            if (button.getAttribute('aria-busy') !== 'true') return;
            button.removeAttribute('aria-busy');
            button.disabled = !!button._uiWasDisabled;
            button.style.minWidth = '';
            if (button._uiOriginal) button.replaceChildren(...button._uiOriginal);
            button._uiOriginal = null;
        }
    }

    // ------------------------------------------------------------------ table states
    // OBE.ui.emptyState({ icon, title, text, action: { label, icon, onClick } }) → element
    function emptyState(options) {
        const opts = Object.assign({ icon: 'inbox', title: t('none'), text: '' }, options || {});
        const box = el('div', 'ui-empty');
        box.appendChild(icon(opts.icon, { size: 'xl' }));
        box.appendChild(el('div', 'ui-empty__title', opts.title));
        if (opts.text) box.appendChild(el('div', 'ui-empty__text', opts.text));
        if (opts.action && opts.action.label) {
            const actions = el('div', 'ui-empty__actions');
            const btn = el('button', 'ui-btn ui-btn--primary ui-btn--sm');
            btn.type = 'button';
            if (opts.action.icon) btn.appendChild(icon(opts.action.icon));
            btn.appendChild(document.createTextNode(opts.action.label));
            btn.addEventListener('click', opts.action.onClick);
            actions.appendChild(btn);
            box.appendChild(actions);
        }
        return box;
    }

    // A full-width table row holding an empty state or a loading indicator.
    function stateRow(colspan, content) {
        const tr = document.createElement('tr');
        const td = el('td', 'ui-table__state');
        td.colSpan = colspan;
        td.appendChild(content);
        tr.appendChild(td);
        return tr;
    }

    function loading(text) {
        const box = el('div', 'ui-loading');
        box.setAttribute('role', 'status');
        const spinner = el('span', 'ui-spinner');
        spinner.setAttribute('aria-hidden', 'true');
        box.append(spinner, document.createTextNode(text || t('loading')));
        return box;
    }

    // ------------------------------------------------------------------ pagination
    // OBE.ui.renderPagination(container, { page, pageSize, total, onChange(page) })
    // Renders "Showing 1–25 of 78" and page buttons into container (replacing its content).
    function renderPagination(container, options) {
        const opts = Object.assign({ page: 1, pageSize: 25, total: 0, onChange: null }, options || {});
        const pages = Math.max(1, Math.ceil(opts.total / opts.pageSize));
        const page = Math.min(Math.max(1, opts.page), pages);
        container.classList.add('ui-pagination');
        container.setAttribute('role', 'navigation');
        container.setAttribute('aria-label', t('pagination'));

        const from = opts.total === 0 ? 0 : (page - 1) * opts.pageSize + 1;
        const to = Math.min(page * opts.pageSize, opts.total);
        const summary = el('span', 'ui-pagination__summary', t('showing')(from, to, opts.total));
        summary.setAttribute('aria-live', 'polite');

        const list = el('ul', 'ui-pagination__pages');
        const go = (p) => { if (typeof opts.onChange === 'function') opts.onChange(p); };

        const arrow = (target, label, iconName, disabled) => {
            const li = document.createElement('li');
            const b = el('button', 'ui-pagination__page');
            b.type = 'button';
            b.setAttribute('aria-label', label);
            b.title = label;
            b.disabled = disabled;
            b.appendChild(icon(iconName, { directional: true }));
            b.addEventListener('click', () => go(target));
            li.appendChild(b);
            return li;
        };

        list.appendChild(arrow(page - 1, t('previous'), 'chevron-left', page <= 1));
        pageWindow(page, pages).forEach((p) => {
            const li = document.createElement('li');
            if (p === null) {
                li.appendChild(el('span', 'ui-pagination__gap', '…'));
            } else {
                const b = el('button', 'ui-pagination__page', p);
                b.type = 'button';
                b.setAttribute('aria-label', t('page') + ' ' + p);
                if (p === page) b.setAttribute('aria-current', 'page');
                b.addEventListener('click', () => go(p));
                li.appendChild(b);
            }
            list.appendChild(li);
        });
        list.appendChild(arrow(page + 1, t('next'), 'chevron-right', page >= pages));

        container.replaceChildren(summary, list);
        return { page, pages, from, to };
    }

    // 1 … 4 5 [6] 7 8 … 20
    function pageWindow(page, pages) {
        if (pages <= 7) return Array.from({ length: pages }, (_, i) => i + 1);
        const result = [1];
        const start = Math.max(2, page - 1);
        const end = Math.min(pages - 1, page + 1);
        if (start > 2) result.push(null);
        for (let p = start; p <= end; p++) result.push(p);
        if (end < pages - 1) result.push(null);
        result.push(pages);
        return result;
    }

    // OBE.ui.paginate(items, page, pageSize) → the slice for that page.
    function paginate(items, page, pageSize) {
        const start = (Math.max(1, page) - 1) * pageSize;
        return items.slice(start, start + pageSize);
    }

    // ------------------------------------------------------------------ sortable headers
    // Markup: <th data-sort-key="code" aria-sort="none"><button class="ui-table__sort">Code</button></th>
    // OBE.ui.bindSort(table, (key, direction) => { ...re-render... }) — cycles none → ascending → descending.
    function bindSort(table, onSort) {
        const headers = Array.from(table.querySelectorAll('th[data-sort-key]'));
        headers.forEach((th) => {
            let btn = th.querySelector('.ui-table__sort');
            if (!btn) {
                btn = el('button', 'ui-table__sort');
                btn.type = 'button';
                while (th.firstChild) btn.appendChild(th.firstChild);
                th.appendChild(btn);
            }
            if (!th.hasAttribute('aria-sort')) th.setAttribute('aria-sort', 'none');
            if (!btn.querySelector('.ui-icon')) btn.appendChild(icon('arrow-up-down'));
            btn.addEventListener('click', () => {
                const current = th.getAttribute('aria-sort');
                const next = current === 'ascending' ? 'descending' : 'ascending';
                headers.forEach(h => h.setAttribute('aria-sort', 'none'));
                th.setAttribute('aria-sort', next);
                const iconUse = btn.querySelector('.ui-icon use');
                if (iconUse) iconUse.setAttribute('href', next === 'ascending' ? '#i-arrow-up' : '#i-arrow-down');
                headers.filter(h => h !== th).forEach(h => {
                    const u = h.querySelector('.ui-icon use');
                    if (u) u.setAttribute('href', '#i-arrow-up-down');
                });
                if (typeof onSort === 'function') onSort(th.dataset.sortKey, next);
            });
        });
    }

    // OBE.ui.compare(a, b) — locale-aware comparison for sorting mixed Arabic/English values and numbers.
    const collator = new Intl.Collator(undefined, { numeric: true, sensitivity: 'base' });
    function compare(a, b) {
        if (a === null || a === undefined || a === '') return (b === null || b === undefined || b === '') ? 0 : 1;
        if (b === null || b === undefined || b === '') return -1;
        if (typeof a === 'number' && typeof b === 'number') return a - b;
        return collator.compare(String(a), String(b));
    }

    // OBE.ui.formatDate(value) — one date format for the whole application, in the interface language.
    function formatDate(value) {
        if (!value) return '';
        const d = new Date(value);
        if (isNaN(d.getTime())) return '';
        return new Intl.DateTimeFormat(lang() === 'ar' ? 'ar-u-nu-latn' : 'en-GB', { day: 'numeric', month: 'short', year: 'numeric' }).format(d);
    }

    // ------------------------------------------------------------------ dropdown menus
    function menuItems(list) {
        return Array.from(list.querySelectorAll('[role="menuitem"]:not([disabled])'));
    }

    function openMenu(menu, focusFirst) {
        const trigger = menu.querySelector('[data-ui-menu-trigger]');
        const list = menu.querySelector('.ui-menu__list');
        if (!trigger || !list) return;
        closeAllMenus(menu);
        list.hidden = false;
        trigger.setAttribute('aria-expanded', 'true');
        if (focusFirst) {
            const items = menuItems(list);
            if (items.length) items[0].focus();
        }
    }

    function closeMenu(menu, returnFocus) {
        const trigger = menu.querySelector('[data-ui-menu-trigger]');
        const list = menu.querySelector('.ui-menu__list');
        if (!list || list.hidden) return;
        list.hidden = true;
        if (trigger) {
            trigger.setAttribute('aria-expanded', 'false');
            if (returnFocus) trigger.focus();
        }
    }

    function closeAllMenus(except) {
        document.querySelectorAll('[data-ui-menu]').forEach(m => { if (m !== except) closeMenu(m, false); });
    }

    function initMenus(root) {
        (root || document).querySelectorAll('[data-ui-menu]').forEach((menu) => {
            if (menu._uiWired) return;
            menu._uiWired = true;
            const trigger = menu.querySelector('[data-ui-menu-trigger]');
            const list = menu.querySelector('.ui-menu__list');
            if (!trigger || !list) return;
            trigger.setAttribute('aria-haspopup', 'menu');
            trigger.setAttribute('aria-expanded', 'false');
            list.hidden = true;

            trigger.addEventListener('click', () => {
                if (list.hidden) openMenu(menu, false); else closeMenu(menu, false);
            });
            trigger.addEventListener('keydown', (e) => {
                if (e.key === 'ArrowDown' || e.key === 'Enter' || e.key === ' ') {
                    e.preventDefault();
                    openMenu(menu, true);
                }
            });
            list.addEventListener('keydown', (e) => {
                const items = menuItems(list);
                const i = items.indexOf(document.activeElement);
                if (e.key === 'ArrowDown') { e.preventDefault(); items[(i + 1) % items.length].focus(); }
                else if (e.key === 'ArrowUp') { e.preventDefault(); items[(i - 1 + items.length) % items.length].focus(); }
                else if (e.key === 'Home') { e.preventDefault(); items[0].focus(); }
                else if (e.key === 'End') { e.preventDefault(); items[items.length - 1].focus(); }
                else if (e.key === 'Escape') { e.preventDefault(); closeMenu(menu, true); }
                else if (e.key === 'Tab') { closeMenu(menu, false); }
            });
            list.addEventListener('click', (e) => {
                if (e.target.closest('[role="menuitem"]')) closeMenu(menu, true);
            });
        });
    }

    document.addEventListener('click', (e) => {
        if (!e.target.closest('[data-ui-menu]')) closeAllMenus(null);
    });

    // ------------------------------------------------------------------ declarative hooks
    // <button data-ui-dialog-open="dialogId"> opens a dialog; <button data-ui-dialog-close> inside one closes it.
    document.addEventListener('click', (e) => {
        const opener = e.target.closest('[data-ui-dialog-open]');
        if (opener) {
            e.preventDefault();
            const dialog = document.getElementById(opener.getAttribute('data-ui-dialog-open'));
            if (dialog) { wireDialog(dialog); openDialog(dialog); }
            return;
        }
        const closer = e.target.closest('[data-ui-dialog-close]');
        if (closer) {
            const dialog = closer.closest('dialog');
            if (dialog) { e.preventDefault(); requestClose(dialog); }
        }
    });

    function initDialogs(root) {
        (root || document).querySelectorAll('dialog.ui-dialog').forEach(wireDialog);
    }

    // ------------------------------------------------------------------ application shell (sidebar drawer)
    const shell = {
        isDrawerMode() {
            return window.matchMedia('(max-width: 1023.98px)').matches;
        },
        setDrawer(open) {
            const sidebar = document.getElementById('sidebar');
            const overlay = document.getElementById('sidebarOverlay');
            const toggle = document.getElementById('sidebarToggle');
            if (!sidebar) return;
            const isOpen = sidebar.classList.contains('open');
            if (open === isOpen) return;
            sidebar.classList.toggle('open', open);
            if (overlay) overlay.classList.toggle('active', open);
            if (toggle) toggle.setAttribute('aria-expanded', String(open));
            document.documentElement.classList.toggle('app-scroll-locked', open);
            if (open) {
                const first = sidebar.querySelector('.app-nav__item[aria-current="page"], .app-nav__item');
                if (first) first.focus();
            } else if (toggle && sidebar.contains(document.activeElement)) {
                toggle.focus();
            }
        },
        toggle() {
            const sidebar = document.getElementById('sidebar');
            if (sidebar) shell.setDrawer(!sidebar.classList.contains('open'));
        },
        init() {
            const sidebar = document.getElementById('sidebar');
            const toggle = document.getElementById('sidebarToggle');
            const overlay = document.getElementById('sidebarOverlay');
            if (!sidebar) return;
            if (toggle) toggle.addEventListener('click', shell.toggle);
            if (overlay) overlay.addEventListener('click', () => shell.setDrawer(false));
            document.addEventListener('keydown', (e) => {
                if (e.key === 'Escape' && sidebar.classList.contains('open')) shell.setDrawer(false);
            });
            sidebar.addEventListener('keydown', (e) => {          // keep Tab inside the open drawer
                if (e.key !== 'Tab' || !sidebar.classList.contains('open')) return;
                const focusables = Array.from(sidebar.querySelectorAll('a[href], button:not([disabled])'))
                    .filter(el => el.offsetParent !== null);   // skip controls hidden in drawer mode
                if (!focusables.length) return;
                const first = focusables[0];
                const last = focusables[focusables.length - 1];
                if (e.shiftKey && document.activeElement === first) { e.preventDefault(); last.focus(); }
                else if (!e.shiftKey && document.activeElement === last) { e.preventDefault(); first.focus(); }
            });
            window.matchMedia('(max-width: 1023.98px)').addEventListener('change', (mq) => {
                if (!mq.matches) shell.setDrawer(false);
                shell.hideTip();
            });
            shell.initCollapse(sidebar);
        },

        // Collapsed rail (1024px and wider). The class is set before first paint by an inline script in
        // _Layout (stored preference, otherwise collapsed below 1280px); this keeps the button in step.
        isCollapsed() {
            return document.documentElement.classList.contains('app-collapsed');
        },
        setCollapsed(collapsed) {
            document.documentElement.classList.toggle('app-collapsed', collapsed);
            try { localStorage.setItem('obe-sidebar', collapsed ? 'collapsed' : 'expanded'); } catch (e) { }
            shell.syncCollapseButton();
            shell.hideTip();
        },
        syncCollapseButton() {
            const btn = document.getElementById('sidebarCollapse');
            if (!btn) return;
            const collapsed = shell.isCollapsed();
            const label = collapsed ? btn.dataset.labelExpand : btn.dataset.labelCollapse;
            btn.setAttribute('aria-expanded', String(!collapsed));
            btn.setAttribute('aria-label', label);
            const text = btn.querySelector('span');
            if (text) text.textContent = label;
            const use = btn.querySelector('.ui-icon use');
            if (use) use.setAttribute('href', collapsed ? '#i-panel-left-open' : '#i-panel-left-close');
        },
        initCollapse(sidebar) {
            const btn = document.getElementById('sidebarCollapse');
            if (btn) btn.addEventListener('click', () => shell.setCollapsed(!shell.isCollapsed()));
            shell.syncCollapseButton();

            // Side tooltips for the collapsed rail: positioned in JS because the nav scrolls (a CSS tooltip
            // would be clipped). Visual only: every item keeps its accessible name (visually hidden text).
            const show = (e) => {
                const target = e.target.closest('[data-rail-tip]');
                if (!target || !shell.isCollapsed() || shell.isDrawerMode()) { shell.hideTip(); return; }
                const text = target.getAttribute('data-rail-tip') || target.textContent.trim();
                if (!text) return;
                let tip = document.getElementById('app-rail-tip');
                if (!tip) {
                    tip = el('div', 'app-rail-tip');
                    tip.id = 'app-rail-tip';
                    tip.setAttribute('aria-hidden', 'true');
                    document.body.appendChild(tip);
                }
                tip.textContent = text;
                tip.hidden = false;
                const r = target.getBoundingClientRect();
                const rtl = document.documentElement.dir === 'rtl';
                tip.style.top = Math.round(r.top + r.height / 2) + 'px';
                tip.style.left = rtl ? '' : Math.round(r.right + 10) + 'px';
                tip.style.right = rtl ? Math.round(window.innerWidth - r.left + 10) + 'px' : '';
            };
            sidebar.addEventListener('pointerover', show);
            sidebar.addEventListener('focusin', show);
            sidebar.addEventListener('pointerleave', shell.hideTip);
            sidebar.addEventListener('focusout', shell.hideTip);
            sidebar.querySelector('.app-nav')?.addEventListener('scroll', shell.hideTip, { passive: true });
            document.addEventListener('keydown', (e) => { if (e.key === 'Escape') shell.hideTip(); });
        },
        hideTip() {
            const tip = document.getElementById('app-rail-tip');
            if (tip) tip.hidden = true;
        }
    };

    // ------------------------------------------------------------------ notice (single-button dialog)
    // OBE.ui.notice({ title, message, okLabel }) → Promise that resolves when it is acknowledged.
    function notice(options) {
        const opts = Object.assign({ title: '', message: '', okLabel: t('ok') }, options || {});
        return new Promise((resolvePromise) => {
            const dialog = el('dialog', 'ui-dialog ui-dialog--sm');
            dialog.setAttribute('data-ui-static', '');
            const titleId = 'ui-notice-title-' + Date.now();
            dialog.setAttribute('aria-labelledby', titleId);
            const header = el('div', 'ui-dialog__header');
            const h = el('h2', 'ui-dialog__title', opts.title);
            h.id = titleId;
            header.appendChild(h);
            dialog.appendChild(header);
            if (opts.message) {
                const body = el('div', 'ui-dialog__body');
                body.appendChild(el('p', null, messageFor(opts.message)));
                dialog.appendChild(body);
            }
            const footer = el('div', 'ui-dialog__footer');
            const ok = el('button', 'ui-btn ui-btn--primary', opts.okLabel);
            ok.type = 'button';
            ok.addEventListener('click', () => closeDialog(dialog));
            footer.appendChild(ok);
            dialog.appendChild(footer);
            dialog.addEventListener('close', () => { dialog.remove(); resolvePromise(); });
            document.body.appendChild(dialog);
            wireDialog(dialog);
            openDialog(dialog);
            ok.focus();
        });
    }

    // ------------------------------------------------------------------ flash (toast shown after the next page load)
    // Pages reload after a successful save (unchanged behaviour); the confirmation survives the reload.
    const FLASH_KEY = 'obe-ui-flash';
    function flash(options) {
        try { sessionStorage.setItem(FLASH_KEY, JSON.stringify(options || {})); } catch (e) { /* storage unavailable */ }
    }
    function consumeFlash() {
        let data = null;
        try {
            data = JSON.parse(sessionStorage.getItem(FLASH_KEY) || 'null');
            sessionStorage.removeItem(FLASH_KEY);
        } catch (e) { data = null; }
        if (data && (data.title || data.message)) toast(data);
    }

    // ------------------------------------------------------------------ forms: inline validation and errors
    // Markup per field: <input id="x" aria-describedby="x-error"> ... <p class="ui-error" id="x-error" hidden></p>
    const form = {
        clear(root) {
            if (!root) return;
            root.querySelectorAll('[aria-invalid="true"]').forEach(f => f.removeAttribute('aria-invalid'));
            root.querySelectorAll('.ui-error').forEach(e => { e.hidden = true; e.replaceChildren(); });
            root.querySelectorAll('.ui-alert[data-form-alert]').forEach(a => { a.hidden = true; });
        },
        invalid(field, message) {
            if (!field) return;
            field.setAttribute('aria-invalid', 'true');
            const err = document.getElementById(field.id + '-error');
            if (err) {
                err.replaceChildren(icon('triangle-alert'), document.createTextNode(message));
                err.hidden = false;
            }
        },
        required(field, message) {
            if (!field) return true;
            const value = (field.value || '').trim();
            if (value) return true;
            form.invalid(field, message || t(field._uiSearch?.hasUnchosenText() ? 'chooseFromList' : 'required'));
            return false;
        },
        focusFirstInvalid(root) {
            const first = root && root.querySelector('[aria-invalid="true"]');
            if (first) first.focus();
        },
        // Form-level message (e.g. a server rule), shown in a hidden .ui-alert[data-form-alert] in the dialog.
        alert(root, message) {
            const box = root && root.querySelector('.ui-alert[data-form-alert]');
            if (!box) { toast({ type: 'error', title: t('error'), message }); return; }
            const body = box.querySelector('.ui-alert__body');
            if (body) body.textContent = messageFor(message);
            box.hidden = false;
            box.scrollIntoView({ block: 'nearest' });
        }
    };

    // ------------------------------------------------------------------ searchable select
    // <select data-ui-search="placeholder" data-ui-search-empty="No matching …"> with <option data-search="text to match">.
    // A search box and a list of results are shown in place of the select. The select stays in the form, hidden, and is the
    // only holder of the value: what is typed is never a value, and typing clears the previous choice at once.
    // Without this script the page shows the ordinary select.

    // The form of a text used for matching only: lower case, without diacritics, tatweel or direction marks; the forms of
    // alef and hamza, ى/ي and ة/ه are treated alike, and Arabic digits match 0-9.
    function searchKey(text) {
        return String(text || '').normalize('NFKD').toLowerCase()
            .replace(/[\u0300-\u036F\u0610-\u061A\u0640\u064B-\u065F\u0670\u06D6-\u06ED\u200B-\u200F\u202A-\u202E\u2066-\u2069]/g, '')
            .replace(/\u0671/g, '\u0627').replace(/\u0649/g, '\u064A').replace(/\u0629/g, '\u0647')
            .replace(/[\u0660-\u0669]/g, d => String(d.charCodeAt(0) - 0x0660))
            .replace(/\s+/g, ' ').trim();
    }

    function initSearchSelects(root) {
        root.querySelectorAll('select[data-ui-search]').forEach(searchSelect);
    }

    function searchSelect(select) {
        if (select._uiSearch) return;
        const items = Array.from(select.options).filter(o => o.value !== '')
            .map(o => ({ value: o.value, label: o.textContent.trim(), key: searchKey(o.dataset.search || o.textContent) }));
        let active = -1;   // index of the highlighted result, moved with the arrow keys

        const box = el('div', 'ui-combobox');
        const group = el('div', 'ui-input-group');
        const input = el('input', 'ui-input');
        const list = el('ul', 'ui-combobox__list');
        const empty = el('p', 'ui-combobox__empty');
        input.type = 'text';
        input.id = select.id + '-search';
        input.autocomplete = 'off';
        input.spellcheck = false;
        input.placeholder = select.dataset.uiSearch;
        input.setAttribute('role', 'combobox');
        input.setAttribute('aria-autocomplete', 'list');
        input.setAttribute('aria-expanded', 'false');
        input.setAttribute('aria-controls', select.id + '-list');
        if (select.required) input.setAttribute('aria-required', 'true');
        if (select.hasAttribute('aria-describedby')) input.setAttribute('aria-describedby', select.getAttribute('aria-describedby'));
        list.id = select.id + '-list';
        list.setAttribute('role', 'listbox');
        list.hidden = true;
        empty.setAttribute('role', 'status');
        group.append(icon('search'), input);
        box.append(group, list, empty);
        select.before(box);
        select.classList.add('ui-combobox__native');

        const label = document.querySelector(`label[for="${select.id}"]`);
        if (label) {
            label.htmlFor = input.id;
            if (!label.id) label.id = select.id + '-label';
            list.setAttribute('aria-labelledby', label.id);
        }

        const isOpen = () => input.getAttribute('aria-expanded') === 'true';
        const hasChoice = () => select.value !== '';

        function setValue(value) {
            if (select.value === value) return;
            select.value = value;
            select.dispatchEvent(new Event('input', { bubbles: true }));
            select.dispatchEvent(new Event('change', { bubbles: true }));
        }
        function close() {
            active = -1;
            input.setAttribute('aria-expanded', 'false');
            input.removeAttribute('aria-activedescendant');
            list.hidden = true;
            list.replaceChildren();
            empty.textContent = '';
        }
        // After a choice the box holds its label, which is not a search: every result is listed.
        function open() {
            const words = hasChoice() ? [] : searchKey(input.value).split(' ');
            const shown = items.filter(item => words.every(w => item.key.includes(w)));
            active = -1;
            input.removeAttribute('aria-activedescendant');
            list.replaceChildren(...shown.map((item, i) => {
                const row = el('li', 'ui-combobox__option', item.label);
                row.id = `${list.id}-${i}`;
                row.dataset.value = item.value;
                row.setAttribute('role', 'option');
                row.setAttribute('aria-selected', String(item.value === select.value));
                return row;
            }));
            list.hidden = shown.length === 0;
            empty.textContent = shown.length ? '' : (items.length ? select.dataset.uiSearchEmpty || t('none') : select.options[0]?.textContent.trim() || t('none'));
            input.setAttribute('aria-expanded', 'true');
            (shown.length ? list : empty).scrollIntoView({ block: 'nearest' });
        }
        function choose(row) {
            input.value = row.textContent;
            setValue(row.dataset.value);
            select.removeAttribute('aria-invalid');   // a message such as "choose from the list" no longer applies
            const error = document.getElementById(select.id + '-error');
            if (error) error.hidden = true;
            close();
            input.focus();
        }
        function move(step) {
            const rows = list.children;
            if (!rows.length) return;
            if (rows[active]) rows[active].classList.remove('is-active');
            active = active < 0 ? (step > 0 ? 0 : rows.length - 1) : (active + step + rows.length) % rows.length;
            rows[active].classList.add('is-active');
            input.setAttribute('aria-activedescendant', rows[active].id);
            rows[active].scrollIntoView({ block: 'nearest' });
        }

        input.addEventListener('input', () => { setValue(''); open(); });
        input.addEventListener('click', () => { if (!isOpen()) open(); });
        input.addEventListener('focus', () => { if (hasChoice()) input.select(); });
        input.addEventListener('keydown', (e) => {
            if (e.isComposing) return;
            if (e.key === 'ArrowDown' || e.key === 'ArrowUp') {
                e.preventDefault();
                if (!isOpen()) open();
                move(e.key === 'ArrowDown' ? 1 : -1);
            } else if (e.key === 'Enter') {
                e.preventDefault();   // never submits the form: a second press after a choice would save it unreviewed
                if (list.children[active]) choose(list.children[active]);
            } else if (!isOpen()) {
                return;   // Escape closes the dialog, as in any other field
            } else if (e.key === 'Escape') {
                e.preventDefault();
                e.stopPropagation();
                close();
            } else if (e.key === 'Tab') {
                close();
            }
        });
        list.addEventListener('mousedown', (e) => e.preventDefault());   // keep the focus in the search box
        list.addEventListener('click', (e) => {
            const row = e.target.closest('[role="option"]');
            if (row) choose(row);
        });
        // On click, not on blur: closing the list moves the buttons below it, and a press on one of them would miss.
        document.addEventListener('click', (e) => { if (isOpen() && !box.contains(e.target) && !label?.contains(e.target)) close(); }, true);
        // form.reset() empties the search box and the select.
        select.form?.addEventListener('reset', close);

        // OBE.form marks and focuses the select; show both on the search box.
        select.focus = () => input.focus();
        new MutationObserver(() => {
            if (select.getAttribute('aria-invalid') === 'true') input.setAttribute('aria-invalid', 'true');
            else input.removeAttribute('aria-invalid');
        }).observe(select, { attributes: true, attributeFilter: ['aria-invalid'] });

        // A value the page or the browser had already set.
        if (hasChoice()) input.value = select.selectedOptions[0].textContent.trim();
        select._uiSearch = { hasUnchosenText: () => !hasChoice() && input.value.trim() !== '' };
    }

    // ------------------------------------------------------------------ data table controller
    // Search, filters, sorting and pagination over an array already in the page (no new endpoints).
    // OBE.ui.createDataTable({
    //   table, tbody, pagination, count, pageSize,
    //   search: <input>, searchText: item => 'text to match',
    //   filters: [{ el: <select>, test: (item, value) => bool }]   // value '' = no filter
    //   sorters: { key: item => value }, defaultSort: { key, dir: 'ascending'|'descending' },
    //   renderRow: item => <tr>, countText: (shown, total) => string,
    //   empty: () => element (no data at all), noResults: () => element (nothing matches) })
    function createDataTable(cfg) {
        const state = { items: [], page: 1, sortKey: null, sortDir: 'ascending', query: '' };
        const pageSize = cfg.pageSize || 25;
        const headers = Array.from(cfg.table.querySelectorAll('thead th'));
        const colspan = headers.length || 1;
        const labels = headers.map(h => h.textContent.trim());

        if (cfg.defaultSort) {
            state.sortKey = cfg.defaultSort.key;
            state.sortDir = cfg.defaultSort.dir || 'ascending';
        }
        if (cfg.sorters) {
            bindSort(cfg.table, (key, dir) => {
                state.sortKey = key; state.sortDir = dir; state.page = 1; render();
                sortChanged(key, dir);
            });
            if (state.sortKey) {
                const th = cfg.table.querySelector(`th[data-sort-key="${state.sortKey}"]`);
                if (th) {
                    th.setAttribute('aria-sort', state.sortDir);
                    const u = th.querySelector('.ui-icon use');
                    if (u) u.setAttribute('href', state.sortDir === 'ascending' ? '#i-arrow-up' : '#i-arrow-down');
                }
            }
        }
        if (cfg.search) {
            let timer = null;
            cfg.search.addEventListener('input', () => {
                clearTimeout(timer);
                timer = setTimeout(() => { state.query = cfg.search.value.trim().toLowerCase(); state.page = 1; render(); }, 120);
            });
        }
        (cfg.filters || []).forEach(f => f.el.addEventListener('change', () => { state.page = 1; render(); }));

        // Optional data-grid controls (both opt-in):
        //   cfg.sortSelect: <select> with "key:ascending|descending" options, used when headers are hidden (list mode);
        //   cfg.clearButton: shown only while a search or filter is applied; resets them.
        function sortChanged(key, dir) {
            if (cfg.sortSelect) {
                const value = `${key}:${dir}`;
                if (Array.from(cfg.sortSelect.options).some(o => o.value === value)) cfg.sortSelect.value = value;
            }
            if (typeof cfg.onSortChange === 'function') cfg.onSortChange(key, dir);
        }
        function updateClear() {
            if (!cfg.clearButton) return;
            cfg.clearButton.hidden = !((cfg.search && cfg.search.value.trim()) || (cfg.filters || []).some(f => f.el.value !== ''));
        }
        if (cfg.sortSelect) {
            cfg.sortSelect.addEventListener('change', () => {
                const [key, dir] = cfg.sortSelect.value.split(':');
                api.setSort(key, dir);
            });
        }
        if (cfg.clearButton) {
            if (cfg.search) cfg.search.addEventListener('input', updateClear);
            (cfg.filters || []).forEach(f => f.el.addEventListener('change', updateClear));
            cfg.clearButton.addEventListener('click', () => api.resetFilters());
            updateClear();
        }

        function filtered() {
            let list = state.items.slice();
            if (state.query && cfg.searchText) {
                list = list.filter(item => String(cfg.searchText(item) || '').toLowerCase().includes(state.query));
            }
            (cfg.filters || []).forEach(f => {
                const value = f.el.value;
                if (value !== '' && value !== undefined) list = list.filter(item => f.test(item, value));
            });
            if (state.sortKey && cfg.sorters && cfg.sorters[state.sortKey]) {
                const getter = cfg.sorters[state.sortKey];
                const dir = state.sortDir === 'descending' ? -1 : 1;
                list.sort((a, b) => compare(getter(a), getter(b)) * dir);
            }
            return list;
        }

        function render() {
            const list = filtered();
            const pages = Math.max(1, Math.ceil(list.length / pageSize));
            if (state.page > pages) state.page = pages;
            cfg.tbody.replaceChildren();
            if (!state.items.length) {
                cfg.tbody.appendChild(stateRow(colspan, cfg.empty ? cfg.empty() : emptyState({})));
            } else if (!list.length) {
                cfg.tbody.appendChild(stateRow(colspan, cfg.noResults ? cfg.noResults() : emptyState({ icon: 'search', title: t('none') })));
            } else {
                paginate(list, state.page, pageSize).forEach(item => {
                    const tr = cfg.renderRow(item);
                    Array.from(tr.children).forEach((td, i) => {
                        if (!td.hasAttribute('data-label') && labels[i]) td.setAttribute('data-label', labels[i]);
                        // Data grid: the header's column id and list-mode role (lead/title/meta) apply to its cells.
                        const h = headers[i];
                        if (h) {
                            if (h.dataset.col && !td.dataset.col) td.dataset.col = h.dataset.col;
                            if (h.dataset.cell && !td.dataset.cell) td.dataset.cell = h.dataset.cell;
                        }
                    });
                    cfg.tbody.appendChild(tr);
                });
            }
            if (cfg.count) {
                cfg.count.textContent = cfg.countText ? cfg.countText(list.length, state.items.length) : String(list.length);
            }
            if (cfg.pagination) {
                if (list.length > pageSize) {
                    cfg.pagination.hidden = false;
                    renderPagination(cfg.pagination, {
                        page: state.page, pageSize, total: list.length,
                        onChange: (p) => { state.page = p; render(); cfg.table.closest('.ui-card, .ui-table-wrap')?.scrollIntoView({ block: 'start', behavior: 'smooth' }); }
                    });
                } else {
                    cfg.pagination.hidden = true;
                    cfg.pagination.replaceChildren();
                }
            }
        }

        const api = {
            setItems(items) { state.items = Array.isArray(items) ? items.slice() : []; render(); },
            render,
            // Sort from a control outside the header (e.g. a "Sort by" select when headers are hidden);
            // keeps the header aria-sort state and arrow icons in step.
            setSort(key, dir) {
                state.sortKey = key; state.sortDir = dir === 'descending' ? 'descending' : 'ascending'; state.page = 1;
                cfg.table.querySelectorAll('th[data-sort-key]').forEach(th => {
                    const active = th.dataset.sortKey === key;
                    th.setAttribute('aria-sort', active ? state.sortDir : 'none');
                    const u = th.querySelector('.ui-icon use');
                    if (u) u.setAttribute('href', active ? (state.sortDir === 'ascending' ? '#i-arrow-up' : '#i-arrow-down') : '#i-arrow-up-down');
                });
                render();
                sortChanged(state.sortKey, state.sortDir);
            },
            // True when a search term or any filter is applied.
            isFiltered() {
                return !!(cfg.search && cfg.search.value.trim()) || (cfg.filters || []).some(f => f.el.value !== '');
            },
            resetFilters() {
                if (cfg.search) cfg.search.value = '';
                state.query = '';
                (cfg.filters || []).forEach(f => { f.el.value = ''; });
                state.page = 1;
                render();
                updateClear();
            }
        };
        return api;
    }

    // ------------------------------------------------------------------ tooltips (opt-in: data-tooltip="text")
    // The tooltip is drawn in CSS on hover and keyboard focus; the control keeps its own aria-label.
    // Escape hides it until the pointer or focus leaves (WCAG 1.4.13, dismissible).
    document.addEventListener('keydown', (e) => {
        if (e.key !== 'Escape') return;
        document.querySelectorAll('[data-tooltip]:hover, [data-tooltip]:focus-visible').forEach(t => t.classList.add('is-tooltip-dismissed'));
    });
    ['mouseout', 'focusout'].forEach(type => document.addEventListener(type, (e) => {
        const t = e.target.closest && e.target.closest('[data-tooltip].is-tooltip-dismissed');
        if (t && !t.contains(e.relatedTarget)) t.classList.remove('is-tooltip-dismissed');
    }));

    // ------------------------------------------------------------------ interface language switch
    // <button data-ui-lang="ar">: stores the preference (presentation only) and reloads the page.
    document.addEventListener('click', (e) => {
        const btn = e.target.closest('[data-ui-lang]');
        if (!btn) return;
        const value = btn.getAttribute('data-ui-lang') === 'ar' ? 'ar' : 'en';
        if (value === lang()) return;
        document.cookie = 'obe-ui-lang=' + value + '; path=/; max-age=31536000; samesite=lax';
        window.location.reload();
    });

    // ------------------------------------------------------------------ public API
    OBE.ui = {
        icon, toast, notice, flash, confirm: confirmDialog, openDialog, closeDialog, requestClose,
        setBusy, emptyState, stateRow, loading,
        renderPagination, paginate, bindSort, compare, formatDate, createDataTable,
        messageFor, initMenus, initDialogs, initSearchSelects, searchKey, lang, t
    };
    OBE.form = form;
    OBE.shell = shell;

    function init() {
        shell.init();
        initMenus(document);
        initDialogs(document);
        initSearchSelects(document);
        getToastRegion();
        consumeFlash();
    }
    if (document.readyState === 'loading') document.addEventListener('DOMContentLoaded', init);
    else init();
})();
