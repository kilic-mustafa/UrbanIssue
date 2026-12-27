/* UrbanIssue — blocks marked data-reveal slide in when they are scrolled into view. Without scripts, or with reduced motion, they are simply there. */
(() => {
    "use strict";
    if (!("IntersectionObserver" in window) || matchMedia("(prefers-reduced-motion: reduce)").matches) return;
    const observer = new IntersectionObserver((entries) => {
        for (const entry of entries) {
            if (!entry.isIntersecting) continue;
            entry.target.classList.remove("reveal-wait");
            observer.unobserve(entry.target);
        }
    }, { threshold: 0.15 });
    for (const element of document.querySelectorAll("[data-reveal]")) {
        if (element.getBoundingClientRect().top < window.innerHeight) continue; // already on screen
        element.classList.add("reveal-wait");
        observer.observe(element);
    }
})();
