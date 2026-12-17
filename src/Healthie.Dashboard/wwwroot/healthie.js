export function setTheme(theme) {
    document.documentElement.setAttribute('data-healthie-theme', theme);
}

export function isTextOverflowing(element) {
    if (!element) return false;
    return element.scrollHeight > element.clientHeight;
}

const dialogState = new WeakMap();

const focusableSelector = [
    'a[href]',
    'button:not([disabled])',
    'input:not([disabled])',
    'select:not([disabled])',
    'textarea:not([disabled])',
    '[tabindex]:not([tabindex="-1"])'
].join(',');

function focusableElements(dialog) {
    return Array.from(dialog.querySelectorAll(focusableSelector))
        .filter(element => element.getClientRects().length > 0);
}

export function activateDialog(dialog, opener) {
    if (!dialog || dialogState.has(dialog)) return;

    // On a slow circuit the user might already have moved from the opener to
    // an item in the drawer before the module finishes loading. Keep that
    // intentional focus and still return to the opener when the drawer closes.
    const active = document.activeElement;
    const returnFocus = opener instanceof HTMLElement ? opener
        : active instanceof HTMLElement ? active : null;

    const trapFocus = event => {
        if (event.key !== 'Tab') return;

        const focusable = focusableElements(dialog);
        if (focusable.length === 0) {
            event.preventDefault();
            dialog.focus();
            return;
        }

        const first = focusable[0];
        const last = focusable[focusable.length - 1];
        const movingBeforeFirst = event.shiftKey
            && (document.activeElement === first || !dialog.contains(document.activeElement));
        const movingAfterLast = !event.shiftKey
            && (document.activeElement === last || !dialog.contains(document.activeElement));

        if (movingBeforeFirst || movingAfterLast) {
            event.preventDefault();
            (movingBeforeFirst ? last : first).focus();
        }
    };

    dialogState.set(dialog, { returnFocus, trapFocus });
    dialog.addEventListener('keydown', trapFocus);

    if (!dialog.contains(active)) {
        const first = focusableElements(dialog)[0] ?? dialog;
        first.focus();
    }
    dialog.dataset.hpmFocusTrap = 'active';
}

export function deactivateDialog(dialog) {
    const state = dialog ? dialogState.get(dialog) : null;
    if (!state) return;

    dialog.removeEventListener('keydown', state.trapFocus);
    dialogState.delete(dialog);
    delete dialog.dataset.hpmFocusTrap;

    if (state.returnFocus?.isConnected) {
        state.returnFocus.focus();
    }
}

// Only move focus when the receipt has wrapped below the list. On a wide screen
// leave it on the selected row, so the keyboard can keep traversing the ledger.
export function focusStackedDetail(detail) {
    if (!detail || !detail.previousElementSibling) return;
    const previous = detail.previousElementSibling.getBoundingClientRect();
    if (detail.getBoundingClientRect().top >= previous.bottom - 1) {
        detail.focus({ preventScroll: true });
        detail.scrollIntoView({ block: 'start' });
    }
}
