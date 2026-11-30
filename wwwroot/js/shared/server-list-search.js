window.setupServerListSearch = (input, rows) => {
    const form = input?.form;
    const pagination = document.getElementById('paginationInfo')?.closest('.pagination');
    if (!form || !rows || !pagination) return;

    let timer;
    let request;

    const cancelSearch = () => {
        clearTimeout(timer);
        request?.abort();
    };

    const refresh = async () => {
        const controller = new AbortController();
        request = controller;
        const url = new URL(form.action);
        const parameters = new URLSearchParams(new FormData(form));
        parameters.set('page', '1');
        url.search = parameters.toString();

        try {
            const response = await fetch(url, { signal: controller.signal });
            if (!response.ok || response.redirected) return;
            const page = new DOMParser().parseFromString(await response.text(), 'text/html');
            const nextRows = page.getElementById(rows.id);
            const nextPagination = page.getElementById('paginationInfo')?.closest('.pagination');
            if (controller.signal.aborted || !nextRows || !nextPagination) return;

            rows.replaceChildren(...nextRows.childNodes);
            pagination.replaceChildren(...nextPagination.childNodes);
            history.replaceState(history.state, '', url);
        } catch (error) {
            if (!controller.signal.aborted) console.error('Error al actualizar la búsqueda:', error);
        }
    };

    input.addEventListener('input', () => {
        cancelSearch();
        timer = setTimeout(refresh, 300);
    });
    form.addEventListener('submit', cancelSearch);
};
