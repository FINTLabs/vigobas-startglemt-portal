document.querySelectorAll(".password-reveal").forEach(function (button) {
    const input = document.getElementById(button.getAttribute("aria-controls"));

    function hidePassword() {
        input.type = "password";
    }

    button.addEventListener("pointerdown", function (event) {
        if (event.button !== 0 || !event.isPrimary) {
            return;
        }

        event.preventDefault();
        button.setPointerCapture(event.pointerId);
        input.type = "text";
    });

    ["pointerup", "pointercancel", "lostpointercapture", "blur"].forEach(function (eventName) {
        button.addEventListener(eventName, hidePassword);
    });

    button.addEventListener("keydown", function (event) {
        if (event.key === " " || event.key === "Enter") {
            event.preventDefault();
            input.type = "text";
        }
    });

    button.addEventListener("keyup", function (event) {
        if (event.key === " " || event.key === "Enter") {
            event.preventDefault();
            hidePassword();
        }
    });

    window.addEventListener("blur", hidePassword);
    window.addEventListener("pagehide", hidePassword);
    document.addEventListener("visibilitychange", function () {
        if (document.hidden) {
            hidePassword();
        }
    });
    button.form.addEventListener("submit", hidePassword);
});
