/** Offers a value to the user as a JSON file. */
export function downloadJson(fileName: string, value: unknown) {
    downloadText(fileName, JSON.stringify(value, null, 2));
}

/** Offers JSON text to the user as a file, as it is: parsing it would round large and very precise numbers. */
export function downloadText(fileName: string, json: string) {
    const url = URL.createObjectURL(new Blob([json], { type: 'application/json' }));
    const link = document.createElement('a');
    link.href = url;
    link.download = fileName;
    link.click();
    // After the browser has taken the file.
    setTimeout(() => {
        URL.revokeObjectURL(url);
    }, 1000);
}
