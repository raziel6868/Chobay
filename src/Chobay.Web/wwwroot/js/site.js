// Chống bấm đúp khi gửi form có thuộc tính data-disable-on-submit
document.addEventListener("submit", function (e) {
    const form = e.target;
    if (!(form instanceof HTMLFormElement)) return;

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

// Điền nhanh tài khoản trải nghiệm trên trang đăng nhập
window.fillDemoLogin = function (email, password) {
    const emailInput = document.getElementById("Email") || document.querySelector('input[name="Email"]');
    const passwordInput = document.getElementById("Password") || document.querySelector('input[name="Password"]');
    if (emailInput) {
        emailInput.value = email || "";
        emailInput.dispatchEvent(new Event("input", { bubbles: true }));
    }
    if (passwordInput) {
        passwordInput.value = password || "Chobay@123";
        passwordInput.dispatchEvent(new Event("input", { bubbles: true }));
    }
};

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
