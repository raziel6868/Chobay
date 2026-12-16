// Chống bấm đúp khi gửi form có thuộc tính data-disable-on-submit
document.addEventListener("submit", function (e) {
    if (e.defaultPrevented) return;
    const form = e.target;
    if (!(form instanceof HTMLFormElement)) return;

    if (typeof form.checkValidity === "function" && !form.checkValidity()) return;
    if (window.jQuery && window.jQuery.validator && window.jQuery(form).data("validator") && !window.jQuery(form).valid()) return;

    const btn = form.querySelector("button[data-disable-on-submit]");
    if (btn) {
        if (btn.dataset.submitted === "1") {
            e.preventDefault();
            return;
        }
        btn.dataset.submitted = "1";
        btn.disabled = true;
        const loadingText = btn.dataset.loadingText;
        if (loadingText) btn.textContent = loadingText;
    }
});

// Chuyển ảnh chính khi bấm ảnh thu nhỏ ở trang chi tiết sản phẩm
window.switchListingImage = function (thumbEl, url) {
    const mainImg = document.getElementById("mainListingImage") || document.querySelector("[data-gallery-main]");
    if (mainImg && url) {
        mainImg.src = url;
    }
    document.querySelectorAll(".gallery-thumb, [data-gallery-thumb]").forEach(function (el) {
        el.classList.remove("active");
    });
    if (thumbEl) {
        thumbEl.classList.add("active");
    }
};

document.addEventListener("click", function (e) {
    const thumb = e.target.closest("[data-gallery-thumb]");
    if (!thumb) return;
    const url = thumb.getAttribute("data-gallery-thumb") || thumb.getAttribute("src");
    if (url) {
        window.switchListingImage(thumb, url);
    }
});
