// Wraps a form submit behind a SweetAlert2 confirmation. Usage: <form onsubmit="return confirmDelete(event)">
function confirmDelete(event) {
    event.preventDefault();
    const form = event.target;

    Swal.fire({
        title: 'هل أنت متأكد؟',
        text: 'لا يمكن التراجع عن هذا الإجراء.',
        icon: 'warning',
        showCancelButton: true,
        confirmButtonText: 'نعم، احذف',
        cancelButtonText: 'إلغاء',
        confirmButtonColor: '#dc3545'
    }).then((result) => {
        if (result.isConfirmed) {
            form.submit();
        }
    });

    return false;
}

// Generic confirmation wrapper for non-delete actions (e.g. "اعتماد ومطابقة المخزون").
// Usage: <form onsubmit="return confirmAction(event, { title: '...', text: '...', confirmText: '...' })">
function confirmAction(event, options) {
    event.preventDefault();
    const form = event.target;

    Swal.fire({
        title: options.title || 'هل أنت متأكد؟',
        text: options.text || 'هل تريد المتابعة؟',
        icon: options.icon || 'question',
        showCancelButton: true,
        confirmButtonText: options.confirmText || 'نعم، متابعة',
        cancelButtonText: 'إلغاء',
        confirmButtonColor: options.confirmColor || '#059669'
    }).then((result) => {
        if (result.isConfirmed) {
            form.submit();
        }
    });

    return false;
}

// Lightweight replacement for DataTables.js — search box + click-to-sort headers + client-side
// pagination, no external table library required.
//
// Usage: <input id="myTable-search" placeholder="بحث..."> ... <table id="myTable">...</table>
//        <script>initSimpleTable('myTable', { pageSize: 15 });</script>
//
// Any header cell with data-sort="text|number" becomes clickable to sort by that column.
function initSimpleTable(tableId, options = {}) {
    const table = document.getElementById(tableId);
    if (!table) return;

    const pageSize = options.pageSize || 15;
    const tbody = table.tBodies[0];
    if (!tbody) return;

    let rows = Array.from(tbody.rows);
    let currentPage = 1;
    let sortColumn = -1;
    let sortAsc = true;

    const searchInput = document.getElementById(tableId + '-search');
    const paginationEl = document.getElementById(tableId + '-pagination');
    const infoEl = document.getElementById(tableId + '-info');

    function getVisibleRows() {
        const term = (searchInput?.value || '').trim().toLowerCase();
        if (!term) return rows;
        return rows.filter(r => r.textContent.toLowerCase().includes(term));
    }

    function render() {
        const visible = getVisibleRows();
        const totalPages = Math.max(1, Math.ceil(visible.length / pageSize));
        currentPage = Math.min(currentPage, totalPages);

        tbody.querySelectorAll('tr').forEach(r => r.style.display = 'none');

        const start = (currentPage - 1) * pageSize;
        visible.slice(start, start + pageSize).forEach(r => r.style.display = '');

        if (infoEl) {
            infoEl.textContent = visible.length === 0
                ? 'لا توجد نتائج'
                : `عرض ${start + 1} إلى ${Math.min(start + pageSize, visible.length)} من ${visible.length}`;
        }

        if (paginationEl) {
            paginationEl.innerHTML = '';
            if (totalPages > 1) {
                for (let p = 1; p <= totalPages; p++) {
                    const btn = document.createElement('button');
                    btn.type = 'button';
                    btn.className = 'btn btn-sm ' + (p === currentPage ? 'btn-primary' : 'btn-outline-secondary') + ' me-1';
                    btn.textContent = p;
                    btn.addEventListener('click', () => { currentPage = p; render(); });
                    paginationEl.appendChild(btn);
                }
            }
        }
    }

    searchInput?.addEventListener('input', () => { currentPage = 1; render(); });

    table.querySelectorAll('thead th[data-sort]').forEach((th, index) => {
        th.style.cursor = 'pointer';
        th.addEventListener('click', () => {
            sortAsc = sortColumn === index ? !sortAsc : true;
            sortColumn = index;
            const type = th.dataset.sort;

            rows.sort((a, b) => {
                let va = a.cells[index]?.textContent.trim() || '';
                let vb = b.cells[index]?.textContent.trim() || '';
                if (type === 'number') {
                    va = parseFloat(va.replace(/[^\d.-]/g, '')) || 0;
                    vb = parseFloat(vb.replace(/[^\d.-]/g, '')) || 0;
                    return sortAsc ? va - vb : vb - va;
                }
                return sortAsc ? va.localeCompare(vb, 'ar') : vb.localeCompare(va, 'ar');
            });

            rows.forEach(r => tbody.appendChild(r));
            currentPage = 1;
            render();
        });
    });

    render();
}

function toast(message, icon = 'success') {
    Swal.fire({ toast: true, position: 'top-end', icon, title: message, showConfirmButton: false, timer: 2500 });
}

// Mobile sidebar toggle (sidebar is fixed off-canvas below the lg breakpoint, see site.css).
document.addEventListener('DOMContentLoaded', function () {
    const sidebar = document.getElementById('sidebar');
    const backdrop = document.getElementById('app-backdrop');
    const toggleBtn = document.getElementById('sidebar-toggle');

    function closeSidebar() {
        sidebar?.classList.remove('show');
        backdrop?.classList.remove('show');
    }

    toggleBtn?.addEventListener('click', function () {
        sidebar?.classList.toggle('show');
        backdrop?.classList.toggle('show');
    });

    backdrop?.addEventListener('click', closeSidebar);

    // Close the off-canvas sidebar automatically after navigating on mobile.
    sidebar?.querySelectorAll('a.nav-link').forEach(link => link.addEventListener('click', closeSidebar));
});

// Desktop sidebar collapse (icon-only mode). State is remembered across visits.
document.addEventListener('DOMContentLoaded', function () {
    const appShell = document.getElementById('app-shell');
    const sidebar = document.getElementById('sidebar');
    const collapseBtn = document.getElementById('sidebar-collapse-toggle');
    const collapseIcon = document.getElementById('sidebar-collapse-icon');
    const STORAGE_KEY = 'gs.sidebarCollapsed';

    function setCollapsed(collapsed) {
        appShell?.classList.toggle('sidebar-collapsed', collapsed);
        sidebar?.classList.toggle('collapsed', collapsed);
        if (collapseIcon) {
            collapseIcon.classList.toggle('bi-chevron-double-right', !collapsed);
            collapseIcon.classList.toggle('bi-chevron-double-left', collapsed);
        }
        collapseBtn?.setAttribute('title', collapsed ? 'فتح القائمة' : 'طي القائمة');
    }

    setCollapsed(localStorage.getItem(STORAGE_KEY) === '1');

    collapseBtn?.addEventListener('click', function () {
        const collapsed = !sidebar?.classList.contains('collapsed');
        setCollapsed(collapsed);
        localStorage.setItem(STORAGE_KEY, collapsed ? '1' : '0');
    });

    // Native tooltips for each link's label, most useful once the sidebar is collapsed to icons.
    sidebar?.querySelectorAll('.nav-link').forEach(function (link) {
        const label = link.querySelector('span')?.textContent.trim();
        if (label) link.setAttribute('title', label);
    });
});
