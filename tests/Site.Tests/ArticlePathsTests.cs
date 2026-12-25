using Shouldly;
using Site.Articles;
using Site.Cms;

namespace Site.Tests;

public class ArticlePathsTests
{
    [Theory]
    [InlineData(1, "/fr-CA/articles")]
    [InlineData(2, "/fr-CA/articles/page/2")]
    public void The_first_page_of_the_list_has_no_number(int page, string path) => ArticlePaths.List("fr-CA", page).ShouldBe(path);

    [Fact]
    public void An_article_with_the_slug_of_another_locale_has_no_path()
    {
        ArticlePaths.Article("fr", new Article { Slug = "hello" }).ShouldBe("/fr/articles/hello");
        ArticlePaths.Article("fr", new Article { Slug = "hello", Fallbacks = new ArticleFallbacks { Slug = "en" } }).ShouldBeNull();
        ArticlePaths.Article("fr", new Article { Slug = "" }).ShouldBeNull();
    }

    [Theory]
    [InlineData("hello", "/en/articles/hello")]
    [InlineData("été", "/en/articles/%C3%A9t%C3%A9")]
    [InlineData("a/b?c", "/en/articles/a%2Fb%3Fc")]
    public void A_slug_is_one_segment(string slug, string path) => ArticlePaths.Article("en", slug).ShouldBe(path);
}
