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
            flowArrows(el.querySelector('svg'), id);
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

// Flow playback: the active link (MermaidRenderer styles it with the blocks-flow animation) gets a big arrowhead
// at the receiving end and a chevron near the sender, both pointing the way the data moves. A reverse step
// (blocks-flow-rev) walks the link against its drawn arrow, so Mermaid's own head is replaced.
const SVG = 'http://www.w3.org/2000/svg';
function flowArrows(svg, id) {
    const links = svg ? [...svg.querySelectorAll('path[style*="blocks-flow"]')] : [];
    if (links.length === 0) return;
    const marker = document.createElementNS(SVG, 'marker');
    Object.entries({ id: id + '-flowhead', viewBox: '0 0 10 10', refX: 10, refY: 5, markerWidth: 4, markerHeight: 4,
                     markerUnits: 'strokeWidth', orient: 'auto-start-reverse' }).forEach(([k, v]) => marker.setAttribute(k, v));
    marker.innerHTML = '<path d="M0,0 L10,5 L0,10 z" fill="#e8590c" stroke="#fff" stroke-width="1"/>';
    (svg.querySelector('defs') ?? svg.insertBefore(document.createElementNS(SVG, 'defs'), svg.firstChild)).appendChild(marker);

    for (const path of links) {
        const reverse = path.getAttribute('style').includes('blocks-flow-rev');
        path.removeAttribute('marker-start');
        path.removeAttribute('marker-end');
        path.setAttribute(reverse ? 'marker-start' : 'marker-end', `url(#${id}-flowhead)`);

        const len = path.getTotalLength();
        if (len < 60) continue;   // short link: the head is enough
        const at = reverse ? len - 35 : 35;   // just out of the sender: the link's label sits in the middle
        const a = path.getPointAtLength(at - 2), b = path.getPointAtLength(at + 2);
        const angle = Math.atan2(b.y - a.y, b.x - a.x) * 180 / Math.PI + (reverse ? 180 : 0);
        const mid = path.getPointAtLength(at);
        const chevron = document.createElementNS(SVG, 'path');
        chevron.setAttribute('d', 'M-7,-8 L7,0 L-7,8 L-3,0 z');
        chevron.setAttribute('fill', '#1f6feb');
        chevron.setAttribute('stroke', '#fff');
        chevron.setAttribute('stroke-width', '1.5');
        chevron.setAttribute('transform', `translate(${mid.x},${mid.y}) rotate(${angle})`);
        (path.closest('.edgePaths')?.parentElement ?? path.parentElement).appendChild(chevron);   // above labels and nodes
    }
}
