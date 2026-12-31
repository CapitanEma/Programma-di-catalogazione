// Se un'immagine non si carica mostra al suo posto nome, set e numero della carta.
function showText(image) {
    const text = document.createElement("span");
    text.className = "card-image card-image-missing";
    text.textContent = image.alt;
    image.replaceWith(text);
}

// L'evento "error" non risale nella pagina: si può solo intercettare in fase di cattura.
document.addEventListener("error", (event) => {
    if (event.target instanceof HTMLImageElement) {
        showText(event.target);
    }
}, true);

for (const image of document.querySelectorAll("img.card-image")) {
    if (image.complete && image.currentSrc && image.naturalWidth === 0) {
        showText(image);
    }
}
