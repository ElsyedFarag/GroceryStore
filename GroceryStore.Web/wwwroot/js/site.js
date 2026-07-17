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

// Standard DataTables init with Arabic-friendly paging labels.
function initDataTable(selector) {
    if ($.fn.DataTable.isDataTable(selector)) return;
    $(selector).DataTable({
        order: [],
        language: {
            search: "بحث:",
            lengthMenu: "عرض _MENU_ عنصر",
            info: "عرض _START_ إلى _END_ من _TOTAL_",
            paginate: { previous: "السابق", next: "التالي" },
            zeroRecords: "لا توجد نتائج",
            emptyTable: "لا توجد بيانات"
        }
    });
}

function toast(message, icon = 'success') {
    Swal.fire({ toast: true, position: 'top-end', icon, title: message, showConfirmButton: false, timer: 2500 });
}
