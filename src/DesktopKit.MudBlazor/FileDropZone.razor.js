export function hitTest(root, xRatio, yRatio) {
    const element = document.elementFromPoint(xRatio * window.innerWidth, yRatio * window.innerHeight);
    return element !== null && element.closest('.dk-file-drop') === root;
}
