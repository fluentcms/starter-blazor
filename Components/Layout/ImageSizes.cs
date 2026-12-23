namespace Site.Components.Layout;

// The `sizes` of images, by which a browser chooses from `srcset`. The column of MainLayout is 39rem wide from 42rem on
// (max-w-2xl less its padding), and as wide as the screen below.
public static class ImageSizes
{
    public const string Column = "(min-width: 42rem) 39rem, 100vw";

    // One of several images side by side in the column.
    public static string PartOfColumn(int images) => $"(min-width: 42rem) {39 / images}rem, {100 / images}vw";
}
