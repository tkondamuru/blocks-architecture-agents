// The only JavaScript in the app: render Mermaid text into an element and report node clicks back to .NET.
mermaid.initialize({ startOnLoad: false, securityLevel: 'strict' });
let seq = 0;

window.blocks = {
    async render(el, text, dotnet) {
        if (!el) return;
        if (!text) { el.innerHTML = ''; el.onclick = null; return; }
        const id = 'mmd' + (++seq);
        try {
            const { svg } = await mermaid.render(id, text);
            el.innerHTML = svg;
        } catch (e) {
            document.getElementById('d' + id)?.remove();
            const pre = document.createElement('pre');
            pre.className = 'diagram-error';
            pre.textContent = (e?.message ?? e) + '\n\n' + text;
            el.replaceChildren(pre);
        }
        el.onclick = dotnet ? ev => {
            const m = ev.target.closest('g[id*="-flowchart-n_"]')?.id.match(/n_([A-Za-z0-9_]+)-\d+$/);
            dotnet.invokeMethodAsync('NodeClicked', m ? 'n_' + m[1] : null);
        } : null;
    },
    scrollBottom(el) { if (el) el.scrollTop = el.scrollHeight; }
};
