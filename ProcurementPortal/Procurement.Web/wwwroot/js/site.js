// Procurement Portal: small page behaviours shared by every screen.
(function ($) {
    'use strict';

    // ------------------------------------------------------------------ Confirmations
    // <form data-confirm="Deactivate X?" data-confirm-title="..."
    //       data-confirm-button="Deactivate" data-confirm-variant="danger">
    var pendingForm = null;
    var modalEl = document.getElementById('confirmModal');
    var modal = modalEl ? new bootstrap.Modal(modalEl) : null;

    $(document).on('submit', 'form[data-confirm]', function (e) {
        var form = this;
        if (form.dataset.confirmed === 'true') { return; }

        // Let client-side validation run first: no confirmation for a form that can't be sent.
        var $form = $(form);
        if ($form.data('validator') && !$form.valid()) { return; }

        if (!modal) {
            if (!window.confirm(form.dataset.confirm)) { e.preventDefault(); }
            return;
        }

        e.preventDefault();
        pendingForm = form;
        document.getElementById('confirmModalTitle').textContent = form.dataset.confirmTitle || 'Please confirm';
        document.getElementById('confirmModalBody').textContent = form.dataset.confirm;
        var ok = document.getElementById('confirmModalOk');
        ok.textContent = form.dataset.confirmButton || 'Confirm';
        ok.className = 'btn btn-' + (form.dataset.confirmVariant || 'danger');
        modal.show();
    });

    $('#confirmModalOk').on('click', function () {
        if (!pendingForm) { return; }
        pendingForm.dataset.confirmed = 'true';
        modal.hide();
        if (pendingForm.requestSubmit) { pendingForm.requestSubmit(); } else { pendingForm.submit(); }
    });

    // Disable a form's submit buttons once it is really being sent (no double posts).
    $(document).on('submit', 'form', function (e) {
        if (e.isDefaultPrevented()) { return; }
        var $form = $(this);
        if ($form.data('validator') && !$form.valid()) { return; }
        setTimeout(function () { $form.find('button[type=submit]').prop('disabled', true); }, 0);
    });

    // ------------------------------------------------------------------ Line items (requests, orders)
    // <div data-lines data-prefix="Items">
    //   rows: [data-line] ... <template data-line-template> ... <button data-add-line>
    // Inputs inside a row use name="Items[__i__].Field"; rows are renumbered after every change.
    function renumber($container) {
        var prefix = $container.data('prefix') || 'Items';
        $container.find('[data-line]').each(function (i) {
            $(this).find('[name]').each(function () {
                this.name = this.name.replace(new RegExp('^' + prefix + '\\[(\\d+|__i__)\\]'), prefix + '[' + i + ']');
                if (this.id) { this.id = this.name.replace(/[\[\]\.]/g, '_'); }
            });
            $(this).find('[data-valmsg-for]').each(function () {
                var v = $(this).attr('data-valmsg-for');
                var pattern = new RegExp('^' + prefix + '\\[(\\d+|__i__)\\]');
                $(this).attr('data-valmsg-for', v.replace(pattern, prefix + '[' + i + ']'));
            });
            $(this).find('[data-line-number]').text(i + 1);
        });
        var count = $container.find('[data-line]').length;
        var min = $container.data('min'); if (min === undefined) { min = 1; }
        $container.find('[data-remove-line]').prop('disabled', count <= min);
        $container.find('[data-lines-empty]').toggleClass('d-none', count > 0);

        var $form = $container.closest('form');
        if ($.validator && $.validator.unobtrusive) {
            $form.removeData('validator').removeData('unobtrusiveValidation');
            $.validator.unobtrusive.parse($form);
        }
        updateTotals($container);
    }

    function updateTotals($container) {
        var grand = 0;
        $container.find('[data-line]').each(function () {
            var $row = $(this);
            var $sel = $row.find('[data-price-source]');
            var price = parseFloat($sel.find('option:selected').data('price') || $sel.data('price') || 0);
            var qty = parseInt($row.find('[data-qty]').val(), 10) || 0;
            var total = price * qty;
            grand += total;
            $row.find('[data-line-price]').text(price ? formatMoney(price) : '–');
            $row.find('[data-line-total]').text(total ? formatMoney(total) : '–');
        });
        $container.closest('form').find('[data-grand-total]').text(formatMoney(grand));
    }

    function formatMoney(n) {
        return n.toLocaleString(undefined, { minimumFractionDigits: 2, maximumFractionDigits: 2 });
    }

    $('[data-lines]').each(function () { renumber($(this)); });

    $(document).on('click', '[data-add-line]', function () {
        var $container = $(this).closest('[data-lines]');
        var html = $container.find('template[data-line-template]').html();
        $container.find('[data-line-list]').append(html);
        renumber($container);
    });

    $(document).on('click', '[data-remove-line]', function () {
        var $container = $(this).closest('[data-lines]');
        $(this).closest('[data-line]').remove();
        renumber($container);
    });

    $(document).on('change input', '[data-lines] [data-price-source], [data-lines] [data-qty]', function () {
        updateTotals($(this).closest('[data-lines]'));
    });

    // Quantity tables (purchase orders): every row has its own qty; total = sum of price x qty.
    function updateQtyTable($table) {
        var grand = 0, lines = 0;
        $table.find('tbody tr').each(function () {
            var price = parseFloat($(this).data('price')) || 0;
            var qty = parseInt($(this).find('[data-qty]').val(), 10) || 0;
            if (qty > 0) { lines++; }
            grand += price * qty;
            $(this).find('[data-line-total]').text(qty > 0 ? formatMoney(price * qty) : '–');
        });
        $table.find('[data-grand-total]').text(formatMoney(grand));
        $table.find('[data-line-count]').text(lines);
    }
    $('[data-qty-table]').each(function () { updateQtyTable($(this)); });
    $(document).on('change input', '[data-qty-table] [data-qty]', function () {
        updateQtyTable($(this).closest('[data-qty-table]'));
    });

    // Filter forms: submit when a select changes.
    $(document).on('change', 'form[data-auto-submit] select', function () {
        $(this).closest('form').trigger('submit');
    });

    // Copy-to-clipboard buttons (temporary passwords).
    $(document).on('click', '[data-copy]', function () {
        var btn = this;
        var text = document.querySelector(btn.dataset.copy).textContent.trim();
        if (navigator.clipboard) {
            navigator.clipboard.writeText(text).then(function () {
                var old = btn.textContent; btn.textContent = 'Copied';
                setTimeout(function () { btn.textContent = old; }, 1500);
            });
        }
    });
})(jQuery);
