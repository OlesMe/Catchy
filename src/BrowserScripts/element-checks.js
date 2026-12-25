// Catchy's element checks, run in the page by the browser library (Playwright: Locator.EvaluateAllAsync), not by the page,
// so the page's Content-Security-Policy does not apply.
//
// (elements, spec, custom) => result | Promise<result>
//   elements  what the locator resolves now
//   spec      { read, test, name, field, text, number, tolerance, min, max, ignoreCase, not, waitMs }
//   custom    the caller's function for read 'custom' (inlined into the script text by the caller), else null
//   result    { count, matches, received, detached, error }
//
// read: 'count' | 'html' | 'box' | 'scrolledToBottom' | 'style' (name) | 'selected' | 'custom'
// test: 'between' (min, max) | 'present' | 'truthy' | 'equals' (text) | 'contains' (text) | 'near' (number, tolerance,
//       field of an object or the value as a number) | 'selected' (text equals the option's text or value)
//
// One element: the script waits in the browser, on every animation frame, until the test result differs from `not` or
// waitMs pass, and ends early with `detached` when the element leaves the document, so that the caller resolves the
// locator again. No element, several elements (`error`, as Playwright's strict mode) and 'count' answer at once: the
// caller polls them.
(elements, spec, custom) => {
  const fold = s => spec.ignoreCase ? String(s).toUpperCase() : String(s);

  const read = e => {
    switch (spec.read) {
      case 'html': return e.innerHTML;
      case 'box': {
        if (!e.getClientRects().length) return null;
        const r = e.getBoundingClientRect();
        return { x: r.x, y: r.y, width: r.width, height: r.height };
      }
      case 'scrolledToBottom': return e.scrollTop + e.clientHeight >= e.scrollHeight - 1;
      case 'style': return getComputedStyle(e)[spec.name];
      case 'selected': return { text: e.options?.[e.selectedIndex]?.text ?? '', value: e.value ?? null };
      case 'custom': return custom(e);
    }
    throw new Error('Catchy element check: unknown read ' + spec.read);
  };

  const test = v => {
    switch (spec.test) {
      case 'between': return v >= spec.min && v <= spec.max;
      case 'present': return v != null;
      case 'truthy': return !!v;
      case 'equals': return v != null && fold(v) === fold(spec.text);
      case 'contains': return v != null && fold(v).includes(fold(spec.text));
      case 'near': {
        const n = v != null && spec.field ? v[spec.field] : typeof v === 'number' ? v : parseFloat(v);
        return Number.isFinite(n) && Math.abs(n - spec.number) <= spec.tolerance;
      }
      case 'selected': return v != null && (fold(v.text) === fold(spec.text) || (v.value != null && fold(v.value) === fold(spec.text)));
    }
    throw new Error('Catchy element check: unknown test ' + spec.test);
  };

  // A value the caller can read back: DOM nodes and functions are not JSON.
  const plain = v => v instanceof Node ? String(v) : typeof v === 'function' ? String(v) : v;

  const count = elements.length;
  if (spec.read === 'count') return { count, matches: test(count), received: count };
  if (count > 1) return { count, matches: false, received: null, error: `strict mode violation: the locator resolved to ${count} elements` };
  if (count === 0) return { count, matches: test(null), received: null };

  const e = elements[0];
  const probe = () => { const v = read(e); return { count, matches: !!test(v), received: plain(v) }; };
  let last = probe();
  if (last.matches !== !!spec.not || !(spec.waitMs > 0)) return last;

  return new Promise((resolve, reject) => {
    let done = false;
    const end = r => { if (!done) { done = true; resolve(r); } };
    // The deadline holds even where animation frames stop (a page in a background tab).
    setTimeout(() => end(last), spec.waitMs);
    const step = () => {
      if (done) return;
      if (!e.isConnected) return end({ ...last, detached: true });
      try { last = probe(); } catch (error) { done = true; return reject(error); }
      if (last.matches !== !!spec.not) return end(last);
      requestAnimationFrame(step);
    };
    requestAnimationFrame(step);
  });
}
