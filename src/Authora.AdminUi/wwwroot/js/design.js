// Copyright(c) Alan Dutton.
// Licensed under the MIT License.
// See the LICENSE file in the project root for license information.

// Applies the design and the background pattern chosen under Settings > Appearance: the default design (admin.css) or
// "Box" (admin-box.css, active while <html data-design="box">), and the grid behind the content (admin.css, while
// <html data-pattern="grid">). /branding.css carries them as the custom properties --authora-design and
// --authora-pattern. A classic script in <head> runs only after the stylesheets above it have loaded, so it can read
// them and set the attributes before the first paint, and the page does not flash in the other look.

(() => {
    const root = document.documentElement;
    const style = getComputedStyle(root);

    if (style.getPropertyValue('--authora-design').trim() === 'box') {
        root.dataset.design = 'box';
    }

    if (style.getPropertyValue('--authora-pattern').trim() === 'grid') {
        root.dataset.pattern = 'grid';
    }
})();
