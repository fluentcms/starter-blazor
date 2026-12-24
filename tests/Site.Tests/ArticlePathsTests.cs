using Shouldly;
using Site.Articles;

namespace Site.Tests;

public class ArticlePathsTests
{
    [Theory]
    [InlineData(1, "/fr-CA/articles")]
    [InlineData(2, "/fr-CA/articles/page/2")]
    public void The_first_page_of_the_list_has_no_number(int page, string path) => ArticlePaths.List("fr-CA", page).ShouldBe(path);

    [Theory]
    [InlineData("hello", "/en/articles/hello")]
    [InlineData("été", "/en/articles/%C3%A9t%C3%A9")]
    [InlineData("a/b?c", "/en/articles/a%2Fb%3Fc")]
    public void A_slug_is_one_segment(string slug, string path) => ArticlePaths.Article("en", slug).ShouldBe(path);
}
