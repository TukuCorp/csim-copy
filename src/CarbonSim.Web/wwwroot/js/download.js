// Hands the browser a text file the server wrote, as a download: the console's setup goes out as a
// scenario file this way without a round trip through an endpoint that could not see the unsaved form.
window.carbonsimDownload = (fileName, text) => {
    const url = URL.createObjectURL(new Blob([text], { type: "application/json" }));
    const link = document.createElement("a");
    link.href = url;
    link.download = fileName;
    document.body.appendChild(link);
    link.click();
    link.remove();
    URL.revokeObjectURL(url);
};
