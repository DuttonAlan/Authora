// Copyright(c) Alan Dutton.
// Licensed under the MIT License.
// See the LICENSE file in the project root for license information.

// The switch between the two designs of the admin interface: the default one (admin.css) and "Box" (admin-box.css,
// active while <html data-design="box">). A classic script in <head>, not a module, so the saved choice applies
// before the first paint and the page does not flash in the other design. The choice is kept in this browser only.

(() => {
    const key = 'authora-admin-design';
    const root = document.documentElement;

    const read = () => {
        try {
            return localStorage.getItem(key) === 'box';
        } catch {
            return false;
        }
    };

    const apply = isBox => {
        if (isBox) {
            root.dataset.design = 'box';
        } else {
            delete root.dataset.design;
        }
    };

    apply(read());

    document.addEventListener('DOMContentLoaded', () => {
        const account = document.getElementById('account');

        if (!account) {
            return;
        }

        const button = document.createElement('button');
        button.type = 'button';
        button.className = 'small design-switch';
        button.title = 'Switch between the default and the Box design';

        const text = document.createElement('span');
        text.className = 'design-switch-text';
        text.textContent = 'Box design';

        const update = () => {
            const isBox = root.dataset.design === 'box';
            button.setAttribute('aria-pressed', String(isBox));
        };

        button.appendChild(text);
        button.addEventListener('click', () => {
            const isBox = root.dataset.design !== 'box';
            apply(isBox);

            try {
                localStorage.setItem(key, isBox ? 'box' : 'default');
            } catch {
                // Without storage the choice lasts until the page is reloaded.
            }

            update();
        });

        update();
        account.before(button);
    });
})();
