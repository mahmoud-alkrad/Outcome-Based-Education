
document.addEventListener("DOMContentLoaded", function () {
    const assistant = document.getElementById("aiAssistant");

    if (!assistant) return;

    const toggleButton = document.getElementById("aiAssistantToggle");
    const closeButton = document.getElementById("aiAssistantClose");
    const panel = document.getElementById("aiAssistantPanel");
    const input = document.getElementById("aiAssistantInput");

    function openAssistant() {
        panel.hidden = false;
        toggleButton.setAttribute("aria-expanded", "true");
        input.focus();
    }

    function closeAssistant() {
        panel.hidden = true;
        toggleButton.setAttribute("aria-expanded", "false");
        toggleButton.focus();
    }

    toggleButton.addEventListener("click", function () {
        if (panel.hidden) {
            openAssistant();
        } else {
            closeAssistant();
        }
    });

    closeButton.addEventListener("click", closeAssistant);

    document.addEventListener("keydown", function (event) {
        if (event.key === "Escape" && !panel.hidden) {
            closeAssistant();
        }
    });
});
