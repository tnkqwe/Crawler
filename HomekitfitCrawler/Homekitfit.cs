using System.Text;
using HtmlAgilityPack;
using CrawlerMain;

namespace HomekitfitCrawler
{
    public class HomekitfitCrawler : Crawler
    {
        private Dictionary<string, List<string>> _foundCategories;
        private string _domain;
        public HomekitfitCrawler(bool isTest = false) : base(isTest)
        {
            _emptyValue = "NODE NOT FOUND";
            _foundCategories = new Dictionary<string, List<string>>();
            _domain = "https://homekitfit.com";
        }
        protected override string GetSettingsFile()
        {
            return "homekitfit";
        }

        protected override void BeforeCrawl()
        {
            //products can have multiple categories, however not all of those categories are listed in a product's page
            //in order to find a product's categories, it must be looked up in each category's listing
            //I scan all the categories' listings first and find wich products are found in each category
            HtmlDocument htmlDoc = MainFunctions.GetHTMLDocument("https://homekitfit.com");
            string categoriesSelector = "//div[contains(@class,'_nav-mobile-inner')]/div/div/ul/li/div/ul[contains(@class,'_navigation-dropdown-list')]/li";
            HtmlNodeCollection mainLinkNodes = htmlDoc.DocumentNode.SelectNodes(categoriesSelector);

            if (mainLinkNodes == null)
            {
                Console.WriteLine("Category links were not found!");
                return;
            }
            for (int ml = 1; ml <= mainLinkNodes.Count; ml++)
            {
                //HtmlNode mainNode = mainLinkNodes[ml - 1];
                string mainCategorySelector = categoriesSelector + "[" + ml + "]";
                HtmlNode mainLinkNode = htmlDoc.DocumentNode.SelectSingleNode(mainCategorySelector + "/a");//the library for parsing HTML does not support selecting children with XML selectors, so in order to select children, I have to use full selectors

                if (mainLinkNode == null)//this is only the <a> element, not the whole <li>
                {
                    continue;
                }

                string mainCategory = mainLinkNode.InnerText.Trim();
                string mainCategoryLink = mainLinkNode.GetAttributeValue("href", "");
                Console.WriteLine(mainCategory);
                SetFoundCategoryForLinks(mainCategoryLink, mainCategory);

                HtmlNodeCollection childNodes = mainLinkNode.SelectNodes(mainCategorySelector + "/div/ul/li/a");
                if (childNodes == null)
                {
                    continue;
                }

                foreach (var childNode in childNodes)
                {
                    string childCategory = childNode.InnerText.Trim();
                    string childCategoryLink = childNode.GetAttributeValue("href", "");
                    Console.WriteLine("   " + childCategory);
                    SetFoundCategoryForLinks(childCategoryLink, mainCategory + " > " + childCategory);
                }
            }

            foreach (var item in _foundCategories)
            {
                Console.WriteLine(item.Key);
                Console.Write("   ");
                foreach (var item1 in item.Value)
                {
                    Console.WriteLine(item1 + ", ");
                }
                Console.WriteLine("");
            }
        }

        protected override void AfterProcessPage(string[] newRow, string url, HtmlDocument htmlDoc)
        {
            if (_foundCategories.ContainsKey(url) == false)
            {
                return;
            }

            List<string> pageCategoriesList = _foundCategories[url];
            if (pageCategoriesList.Count == 0)
            {
                return;
            }

            int col = GetColumnIndex("categories");
            StringBuilder categories = new StringBuilder("");
            string first = "";
            for (int pc = 0; pc < pageCategoriesList.Count; pc++)
            {
                categories.Append(first + pageCategoriesList[pc]);
                first = ", ";
            }
            newRow[col] = categories.ToString();
        }

        private void SetFoundCategoryForLinks(string categoryURL, string categoryName)
        {
            if (categoryURL == "" || categoryURL.Contains("javascript"))
            {
                Console.WriteLine("No link found for the listing page - probably something weird about the page.");
                return;
            }

            List<string> foundPages = new List<string>();
            HtmlDocument listingPageDoc = MainFunctions.GetHTMLDocument(categoryURL, _domain);

            if (listingPageDoc == null)
            {
                Console.WriteLine("Failed to load URL " + categoryURL);
                return;
            }

            while (true)
            {
                HtmlNodeCollection allPageNodes = listingPageDoc.DocumentNode.SelectNodes("//a[contains(@class,'_product-image-thumb')]");
                if (allPageNodes == null)
                {
                    Console.WriteLine("Could not find any page links!");
                }
                else
                {
                    foreach (var pageLinkNode in allPageNodes)
                    {
                        string pageLink = pageLinkNode.GetAttributeValue("href", "");
                        if (pageLink != "")
                        {
                            foundPages.Add(pageLink);
                        }
                    }
                }

                HtmlNode nextPageNode = listingPageDoc.DocumentNode.SelectSingleNode("//ul[contains(@class,'pagination')]/li[contains(@class,'next')]/a");
                if (nextPageNode == null)
                {
                    Console.WriteLine("No link found for the next listing page - probably reached the end of the listing.");
                    break;
                }
                string nextListingPage = nextPageNode.GetAttributeValue("href", "");
                if (nextListingPage == "" || nextListingPage.Contains("javascript"))
                {
                    Console.WriteLine("No link found for the next listing page - probably reached the end of the listing.");
                    break;
                }
                listingPageDoc = MainFunctions.GetHTMLDocument(nextListingPage, _domain);

                if (listingPageDoc == null)
                {
                    Console.WriteLine("No link found for the next listing page - probably reached the end of the listing.");
                    break;
                }
            }

            foreach (var pageLink in foundPages)
            {
                if (_foundCategories.ContainsKey(pageLink) == false)
                {
                    _foundCategories.Add(pageLink, new List<string>());
                }
                _foundCategories[pageLink].Add(categoryName);
            }
        }
    }
}
