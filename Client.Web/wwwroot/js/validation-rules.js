(function ($) {
    if (!$ || !$.validator || !$.validator.unobtrusive) {
        return;
    }

    $.validator.addMethod("requiredifdelivery", function (value, element, params) {
        const chosen = $(element.form).find('input[name="' + params.other + '"]:checked').val();
        if (chosen !== params.value) {
            return true;
        }

        return $.trim(value).length >= (Number(params.min) || 1);
    });

    $.validator.unobtrusive.adapters.add("requiredifdelivery", ["other", "value", "min"], function (options) {
        options.rules.requiredifdelivery = { other: options.params.other, value: options.params.value, min: options.params.min };
        options.messages.requiredifdelivery = options.message;
    });
})(window.jQuery);
