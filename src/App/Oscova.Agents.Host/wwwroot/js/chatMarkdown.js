import { copyToClipboard } from './utils.js';

// Apply server-rendered Markdown in place, including blocks inside lists, quotes and table cells.
function updateChildren(parent, incoming) {
    let current = parent.firstChild;
    for (const next of Array.from(incoming.childNodes)) {
        if (!current) {
            parent.append(next);
            continue;
        }

        const key = next.dataset?.chatBlock;
        if (current.nodeName !== next.nodeName || current.dataset?.chatBlock !== key) {
            // A loose list can rewrap its introduction before a quote containing a focused block.
            const blockKey = key ?? next.querySelector?.('[data-chat-block]')?.dataset.chatBlock;
            let existing = blockKey && parent.querySelector(`[data-chat-block="${CSS.escape(blockKey)}"]`);
            while (existing && existing.parentElement !== parent) {
                existing = existing.parentElement;
            }

            if (existing?.nodeName !== next.nodeName || existing.dataset.chatBlock !== key ||
                !(current.compareDocumentPosition(existing) & Node.DOCUMENT_POSITION_FOLLOWING)) {
                parent.insertBefore(next, current);
                continue;
            }

            while (current !== existing) {
                const obsolete = current;
                current = current.nextSibling;
                obsolete.remove();
            }
        }

        if (current.nodeType === Node.ELEMENT_NODE) {
            // Buttons and their temporary Copied feedback belong to the browser.
            if (!current.classList.contains('custom-chat-block-toolbar') && !current.isEqualNode(next)) {
                for (const attribute of Array.from(current.attributes)) {
                    if (!next.hasAttribute(attribute.name)) { current.removeAttribute(attribute.name); }
                }
                for (const attribute of next.attributes) {
                    if (current.getAttribute(attribute.name) !== attribute.value) {
                        current.setAttribute(attribute.name, attribute.value);
                    }
                }
                updateChildren(current, next);
            }
        } else if (current.nodeValue !== next.nodeValue) {
            current.nodeValue = next.nodeValue;
        }
        current = current.nextSibling;
    }

    while (current) {
        const obsolete = current;
        current = current.nextSibling;
        obsolete.remove();
    }
}

function tableCellText(cell) {
    if (!cell.querySelector('math[data-tex]')) { return cell.innerText; }

    const copy = cell.cloneNode(true);
    for (const math of copy.querySelectorAll('math[data-tex]')) { math.replaceWith(math.getAttribute('data-tex')); }
    for (const lineBreak of copy.querySelectorAll('br')) { lineBreak.replaceWith('\n'); }
    return copy.textContent;
}

// Markdown is sanitized by the server. These controls add no author-supplied HTML.
export function enhance(root, dotNet, labels) {
    // Streaming can replace the rendered root before this browser call arrives.
    if (!root) { return null; }
    const stopped = new AbortController();
    const timers = new Set();

    function button(label, icon) {
        const element = document.createElement('button');
        element.type = 'button';
        element.className = 'btn btn-ghost btn-xs btn-square';
        element.title = label;
        element.setAttribute('aria-label', label);
        const glyph = document.createElement('iconify-icon');
        glyph.setAttribute('icon', icon);
        glyph.setAttribute('width', '14');
        glyph.setAttribute('height', '14');
        glyph.setAttribute('aria-hidden', 'true');
        element.append(glyph);
        return element;
    }

    function bindBlock(block) {
        const isTable = block.tagName === 'TABLE';
        const scroll = block.parentElement;
        const toolbar = scroll.previousElementSibling;
        const code = isTable ? null : block.querySelector('code');
        const language = Array.from(code?.classList ?? []).find(value => value.startsWith('language-'))?.slice(9);
        let label = toolbar.querySelector('span');
        if (language) {
            if (!label) {
                label = document.createElement('span');
                label.className = 'custom-chat-code-language';
                toolbar.prepend(label);
            }
            if (label.textContent !== language) { label.textContent = language; }
        } else {
            label?.remove();
        }

        if (toolbar.querySelector('button')) { return; }
        const copy = button(labels.copy, 'lucide:copy');
        copy.setAttribute('aria-live', 'polite');
        copy.addEventListener('click', async () => {
            // Read on click so each block copies the current displayed text, never its toolbar.
            const content = scroll.firstElementChild;
            const text = isTable
                ? Array.from(content.rows, row => Array.from(row.cells,
                    cell => tableCellText(cell).replace(/[\r\n\t]+/g, ' ').trim()).join('\t')).join('\n')
                : (content.querySelector('code') ?? content).textContent;
            if (!await copyToClipboard(text)) {
                await dotNet.invokeMethodAsync('CopyFailed');
                return;
            }
            if (stopped.signal.aborted) { return; }
            const glyph = copy.querySelector('iconify-icon');
            glyph.setAttribute('icon', 'lucide:check');
            copy.classList.add('text-success');
            copy.title = labels.copied;
            copy.setAttribute('aria-label', labels.copied);
            copy.disabled = true;
            const timer = setTimeout(() => {
                timers.delete(timer);
                glyph.setAttribute('icon', 'lucide:copy');
                copy.classList.remove('text-success');
                copy.title = labels.copy;
                copy.setAttribute('aria-label', labels.copy);
                copy.disabled = false;
            }, 2000);
            timers.add(timer);
        }, { signal: stopped.signal });
        toolbar.append(copy);

        if (isTable) {
            const expand = button(labels.expand, 'lucide:maximize-2');
            expand.addEventListener('click', () => {
                const tables = Array.from(root.querySelectorAll('table'));
                return dotNet.invokeMethodAsync('ExpandTable', tables.indexOf(scroll.firstElementChild));
            }, { signal: stopped.signal });
            toolbar.append(expand);
        }
    }

    function bindControls() {
        for (const block of root.querySelectorAll('.custom-chat-block-scroll > :is(table, pre)')) {
            bindBlock(block);
        }
    }

    bindControls();
    return {
        update(html) {
            const template = document.createElement('template');
            template.innerHTML = html;
            updateChildren(root, template.content);
            bindControls();
        },
        dispose() {
            stopped.abort();
            for (const timer of timers) { clearTimeout(timer); }
            timers.clear();
        }
    };
}
