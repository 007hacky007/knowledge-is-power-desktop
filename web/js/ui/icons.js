// Our own simple line icons (24x24, stroke = currentColor). In art mode an icon
// with an atlas counterpart shows that sprite instead (an SVG whose viewBox
// crops the atlas), so callers always get an SVGElement.

const NS = 'http://www.w3.org/2000/svg';

const FILL = { fill: 'currentColor', stroke: 'none' };

export const ICONS = {
  'chevron-left': [
    ['path', { d: 'M15 5l-7 7 7 7' }],
  ],
  'chevron-right': [
    ['path', { d: 'M9 5l7 7-7 7' }],
  ],
  camera: [
    ['rect', { x: 2, y: 7, width: 20, height: 14, rx: 2 }],
    ['path', { d: 'M8 7l2-3h4l2 3' }],
    ['circle', { cx: 12, cy: 14, r: 4 }],
  ],
  flip: [
    ['path', { d: 'M4 12a8 8 0 0 1 14-5.3' }],
    ['path', { d: 'M18 3v4h-4' }],
    ['path', { d: 'M20 12a8 8 0 0 1-14 5.3' }],
    ['path', { d: 'M6 21v-4h4' }],
  ],
  tv: [
    ['rect', { x: 2, y: 4, width: 20, height: 14, rx: 2 }],
    ['path', { d: 'M8 21h8M12 18v3' }],
  ],
  leave: [
    ['path', { d: 'M10 4H5v16h5' }],
    ['path', { d: 'M15 8l4 4-4 4' }],
    ['path', { d: 'M19 12H9' }],
  ],
  check: [
    ['path', { d: 'M4 12.5l5 5L20 6.5' }],
  ],
  retake: [
    ['path', { d: 'M3.5 12a8.5 8.5 0 1 0 2.6-6.1' }],
    ['path', { d: 'M3 3v5h5' }],
  ],
  pause: [
    ['rect', { x: 6, y: 5, width: 4, height: 14, rx: 1, ...FILL }],
    ['rect', { x: 14, y: 5, width: 4, height: 14, rx: 1, ...FILL }],
  ],
  warning: [
    ['path', { d: 'M12 3l10 18H2z' }],
    ['path', { d: 'M12 10v5' }],
    ['circle', { cx: 12, cy: 18, r: 0.8, ...FILL }],
  ],
  connection: [
    ['path', { d: 'M2 9a15 15 0 0 1 20 0' }],
    ['path', { d: 'M5.5 12.5a10 10 0 0 1 13 0' }],
    ['path', { d: 'M9 16a5 5 0 0 1 6 0' }],
    ['circle', { cx: 12, cy: 19.5, r: 1.2, ...FILL }],
  ],
  close: [
    ['path', { d: 'M6 6l12 12M18 6L6 18' }],
  ],
  bomb: [
    ['circle', { cx: 11, cy: 14, r: 7 }],
    ['path', { d: 'M15 8l2-2' }],
    ['path', { d: 'M18 3l.5 1.5L20 5l-1.5.5L18 7l-.5-1.5L16 5l1.5-.5z', ...FILL }],
  ],
  ice: [
    ['path', { d: 'M12 2v20M3.3 7l17.4 10M3.3 17L20.7 7' }],
    ['path', { d: 'M9 4l3 2 3-2M9 20l3-2 3 2' }],
  ],
  star: [
    ['path', { d: 'M12 3l2.7 5.6 6.1.8-4.5 4.2 1.2 6L12 16.7 6.5 19.6l1.2-6L3.2 9.4l6.1-.8z' }],
  ],
  link: [
    ['path', { d: 'M10 14a4 4 0 0 0 5.7 0l3-3a4 4 0 0 0-5.7-5.7l-1 1' }],
    ['path', { d: 'M14 10a4 4 0 0 0-5.7 0l-3 3a4 4 0 0 0 5.7 5.7l1-1' }],
  ],
  person: [
    ['circle', { cx: 12, cy: 8, r: 4 }],
    ['path', { d: 'M4 21c1-4.5 4-7 8-7s7 2.5 8 7' }],
  ],
};

// Atlas sprite names (from the app's GUI atlas) for art mode.
export const ICON_SPRITES = {
  camera: 'icon_camera',
  flip: 'icon_flip',
  tv: 'icon_tv',
  leave: 'icon_leave',
  check: 'icon_confirm_tick',
  retake: 'icon_retake',
  warning: 'icon_warning',
  connection: 'icon_connection1',
  close: 'icon_dismiss_cross',
};

function svgEl(tag, attrs) {
  const el = globalThis.document.createElementNS(NS, tag);
  for (const [k, v] of Object.entries(attrs || {})) el.setAttribute(k, String(v));
  return el;
}

export function createIcon(name, { assets } = {}) {
  const svg = svgEl('svg', { class: `icon icon-${name}`, 'aria-hidden': 'true', focusable: 'false' });
  const spriteName = assets && assets.mode === 'art' ? ICON_SPRITES[name] : null;
  const sprite = spriteName && assets.sprite ? assets.sprite(spriteName) : null;
  if (sprite) {
    // The outer viewBox is the sprite size; the inner svg crops the atlas and
    // clips it, so neighbouring sprites never show around the icon.
    svg.setAttribute('viewBox', `0 0 ${sprite.w} ${sprite.h}`);
    svg.setAttribute('preserveAspectRatio', 'xMidYMid meet');
    svg.classList.add('icon-art');
    const crop = svgEl('svg', { x: 0, y: 0, width: sprite.w, height: sprite.h, viewBox: `${sprite.x} ${sprite.y} ${sprite.w} ${sprite.h}`, overflow: 'hidden' });
    crop.appendChild(svgEl('image', { href: sprite.url, x: 0, y: 0, width: sprite.sheetW, height: sprite.sheetH }));
    svg.appendChild(crop);
    return svg;
  }
  svg.setAttribute('viewBox', '0 0 24 24');
  svg.setAttribute('fill', 'none');
  svg.setAttribute('stroke', 'currentColor');
  svg.setAttribute('stroke-width', '2');
  svg.setAttribute('stroke-linecap', 'round');
  svg.setAttribute('stroke-linejoin', 'round');
  const shapes = ICONS[name] || [['circle', { cx: 12, cy: 12, r: 8 }]];
  for (const [tag, attrs] of shapes) svg.appendChild(svgEl(tag, attrs));
  return svg;
}

// Bound helper for ctx.icon.
export function iconFactory(assets) {
  return (name) => createIcon(name, { assets });
}
