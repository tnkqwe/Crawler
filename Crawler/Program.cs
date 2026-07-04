//using HtmlAgilityPack;
//using System.Net;
//using System.Text;
//using System.Text.Json.Nodes;
//using HomekitfitCrawler;
using CrawlerMain;

namespace Crawler
{
    internal class Program
    {
        static void Main(string[] args)
        {
            CrawlerMain.Crawler testCrawl = new HomekitfitCrawler.HomekitfitCrawler(true);
            testCrawl.DoCrawling();
            MainFunctions.SaveFoundImagesFile();
            Console.WriteLine("Total number of fetches: " + MainFunctions.fetchCount);
        }
    }
    /*
    public abstract class Crawler
    {
        private JsonNode _settings;//the settings
        protected string _settingsFile;//the file to read the settings from
        private bool _successfulLoad;//was loading successful
        private string[] _pageLinks;//found page links to crawl
        private bool _isTesting = false;//should the testing links be scanned
        private Dictionary<string, Delegate> _functions;//functions to call when crawling a page
        private Dictionary<string, int> _columns;//columns of the resulting CSV file: the key is the name of the column, the value is the number of the column
        private Dictionary<string, string[]> _values;
        
        protected string _emptyValue = "";

        public Crawler(bool isTest = false)
        {
            string readContents = "[]";
            using (StreamReader streamReader = new StreamReader("settings/" + GetSettingsFile() + ".json"))
            {
                readContents = streamReader.ReadToEnd();
            }
            _settings = new JsonObject();
            _settings = JsonObject.Parse(readContents);

            if (_settings["enableTest"].ToString() == "true")
            {
                _isTesting = true;
            }
            else
            {
                _isTesting = false;
            }

            _columns = new Dictionary<string, int>();
            _values = new Dictionary<string, string[]>();
            JsonObject settingsObj = _settings.AsObject();
            if (settingsObj.ContainsKey("functions"))
            {
                JsonObject functionsObj = settingsObj["functions"].AsObject();
                int count = 0;
                foreach (var item in functionsObj)
                {
                    _columns.Add(item.Key, count);
                    count++;
                }
            }

            SetFunctions();
        }
        protected int GetColumnIndex(string columnName)
        {
            return _columns[columnName];
        }
        protected abstract string GetSettingsFile();

        public void DoCrawling()
        {
            BeforeCrawl();

            //get all page links from listing pages
            if (_isTesting)
            {
                Console.WriteLine("Doing test crawl...");
                JsonArray linksArr = _settings["testPages"].AsArray();

                _pageLinks = new string[linksArr.Count];
                for (int l = 0; l < linksArr.Count; l++)
                {
                    _pageLinks[l] = linksArr[l].ToString();
                }
            }
            else
            {
                Console.WriteLine("Doing full crawl...");
                _pageLinks = GetPageLinks();
                //load links for crawling from listings
            }

            for (int l = 0; l < _pageLinks.Length; l++)
            {
                ProcessPage(_pageLinks[l]);
            }

            AfterCrawl(_values);

            Directory.CreateDirectory(_settings["title"].ToString());

            if (_settings["output"].ToString() == "json")
            {
                string[] columns = new string[_columns.Count];
                foreach (var colKey in _columns)
                {
                    columns[GetColumnIndex(colKey.Key)] = colKey.Key;
                }
                JsonObject outputJSON = new JsonObject();

                JsonArray columnsJSON = new JsonArray();
                for (int col = 0; col < columns.Length; col++)
                {
                    columnsJSON.Add(columns[col]);
                }

                outputJSON["columns"] = columnsJSON;

                JsonObject valuesJSON = new JsonObject();
                foreach (var value in _values)
                {
                    JsonArray valueArrJSON = new JsonArray();
                    for (int val = 0; val < value.Value.Length; val++)
                    {
                        valueArrJSON.Add(value.Value[val]);
                    }

                    valuesJSON[value.Key] = valueArrJSON;
                }
                outputJSON["values"] = valuesJSON;

                //Console.WriteLine(outputJSON.ToString());

                using (StreamWriter outputJSONStream = new StreamWriter(_settings["title"].ToString() + "/result.json", append: false, Encoding.UTF8))
                {
                    outputJSONStream.WriteLine(outputJSON.ToString());
                }
            }
            else if (_settings["output"].ToString() == "csv")
            {
                string[] columns = new string[_columns.Count + 1];
                foreach (var colKey in _columns)
                {
                    columns[GetColumnIndex(colKey.Key)] = colKey.Key;
                }
                columns[_columns.Count] = "url";

                List<string[]> CSVValues = new List<string[]>();
                int lineCount = 0;
                foreach (var value in _values)
                {
                    string[] newLine = new string[value.Value.Length + 1];

                    for (int val = 0; val < value.Value.Length; val++)
                    {
                        newLine[val] = value.Value[val];
                    }

                    newLine[value.Value.Length] = value.Key;
                    CSVValues.Add(newLine);
                    lineCount++;
                }
                //using fastCSV, because it allows columns to be set up on runtime, while CSVHelper requires the columns to be set on compile time
                fastCSV.WriteFile<string[]>(
                    _settings["title"].ToString() + "/result.csv",   // filename
                    columns, // headers
                    ',',               // delimiter
                    CSVValues,              // list of data to save
                    (o, c) =>          // from object function; code is copy-pasted from the factCSV GitHub
                    {
                        for (int col = 0; col < o.Length; col++)
                        {
                            if (o[col] == null)
                            {
                                c.Add("");
                            }
                            else
                            {
                                c.Add(o[col]);
                            }
                            
                        }
                    }
                );

                Console.WriteLine("CSV file generated!");
            }
            //save data into a CSV or JSON, depending on the settings
        }
        protected string[] GetPageLinks()
        {
            JsonObject settingsObj = _settings.AsObject();
            if (settingsObj.ContainsKey("listings") == false || settingsObj.ContainsKey("listingSelector") == false)
            {
                return Array.Empty<string>();
            }

            Dictionary<string, bool> foundLinks = new Dictionary<string, bool>();
            JsonArray listings = settingsObj["listings"].AsArray();

            foreach (var item in listings)
            {
                string listingPageBaseURL = item.ToString();
                for (int pn = 1; ;pn++)
                {
                    string listingPageURL = listingPageBaseURL.Replace("[PAGE]", pn.ToString());
                    Console.WriteLine("Scanning listing page: " + listingPageURL);

                    string listingPage = MainFunctions.GetPageSource(listingPageURL);

                    if (listingPage == "")
                    {
                        Console.WriteLine("Failed to load " + listingPageURL);
                        continue;
                    }

                    HtmlDocument htmlDoc = new HtmlDocument();
                    htmlDoc.LoadHtml(listingPage);
                    HtmlNodeCollection listingItems = htmlDoc.DocumentNode.SelectNodes(settingsObj["listingSelector"].ToString());

                    if (listingItems == null || listingItems.Count <= 0)
                    {
                        break;
                    }

                    foreach (var listingItem in listingItems)
                    {
                        string foundLink = listingItem.GetAttributeValue("href", "");
                        if (foundLink != "" && foundLinks.ContainsKey(foundLink) == false)
                        {
                            Console.WriteLine("   Found new item: " + foundLink);
                            foundLinks.Add(foundLink, true);
                        }
                    }
                }
            }

            if (foundLinks.Count <= 0)
            {
                return Array.Empty<string>();
            }

            return foundLinks.Keys.ToArray();
        }
        protected virtual void BeforeCrawl()
        {
            Console.WriteLine("Doing stuff before crawling - base function...");
        }
        protected virtual void AfterCrawl(Dictionary<string, string[]> values)
        {
            Console.WriteLine("Doing stuff after crawling - base function...");
        }
        private void ProcessPage(string url)
        {
            Console.WriteLine("Processing: " + url);
            string[] newRow = new string[_columns.Count];
            string loadedData = MainFunctions.GetPageSource(url);

            if (loadedData == "")
            {
                Console.WriteLine("Failed to load " + url);
                return;
            }

            HtmlDocument htmlDoc = new HtmlDocument();
            htmlDoc.LoadHtml(loadedData);

            BeforeProcessPage(newRow, url, htmlDoc);

            //here be the page processing
            Console.WriteLine("Processing page " + url + "...");
            JsonObject functionsObj = _settings["functions"].AsObject();
            //HtmlNodeCollection testNode = htmlDoc.DocumentNode.SelectNodes("//a");

            foreach (var item in functionsObj)
            {
                JsonArray funcData = item.Value.AsArray();

                if (funcData.Count < 2)
                {
                    continue;
                }

                string key = item.Key;
                int column = GetColumnIndex(key);

                string selectedFunc = funcData[0].ToString();
                string selector = funcData[1].ToString();

                HtmlNode scanNode = htmlDoc.DocumentNode.SelectSingleNode(selector);

                if (scanNode == null)
                {
                    newRow[column] = "";
                    continue;
                }

                
                if (_functions.ContainsKey(selectedFunc) == false)
                {
                    newRow[column] = "";
                    continue;
                }

                string[] funcDataStrArr = new string[funcData.Count];
                for (int ds = 0; ds < funcData.Count; ds++)
                {
                    funcDataStrArr[ds] = funcData[ds].ToString();
                }
                string result = _functions[selectedFunc].DynamicInvoke(url, scanNode, selector, funcDataStrArr).ToString();
                if (result == null)
                {
                    result = "";
                }
                newRow[column] = result;
                
            }

            AfterProcessPage(newRow, url, htmlDoc);

            _values.Add(url, newRow);

            foreach (var item in functionsObj)
            {
                JsonArray funcData = item.Value.AsArray();

                string key = item.Key;
                int column = GetColumnIndex(key);

                if (funcData.Count <= 0 || funcData[funcData.Count - 1].ToString() != "noPrint")//the last item must be called "noPrint", in order not to require to type empty strings in a specific index
                {
                    Console.WriteLine(key + ": " + newRow[column]);
                }
                else
                {
                    Console.WriteLine(key + ": " + "Reuslt is set to not be printed. I am sure everything is fine!");
                }

            }
            Console.WriteLine("==============================================================");
        }
        protected virtual void BeforeProcessPage(string[] newRow, string url, HtmlDocument htmlDoc)
        {
            Console.WriteLine("Before processing - base function");
        }
        protected virtual void AfterProcessPage(string[] newRow, string url, HtmlDocument htmlDoc)
        {
            Console.WriteLine("After processing - base function");
        }

        protected void SetFunctions()
        {
            _functions = new Dictionary<string, Delegate>();
            _functions["GetText"] = GetText;
            _functions["GetHTML"] = GetHTML;
            _functions["GetHTMLNoAttr"] = GetHTMLNoAttr;
            _functions["GetImage"] = GetImage;
            _functions["GetImages"] = GetImages;
        }
        protected void AddFunction(string funcName, Delegate function)
        {
            _functions[funcName] = function;
        }
        protected string GetText(string url, HtmlNode node, string selector, string[] settings)
        {
            if (node == null)
            {
                return "";
            }

            return node.InnerText;
        }
        protected string GetHTML(string url, HtmlNode node, string selector, string[] settings)
        {
            if (node == null)
            {
                return "";
            }

            return node.InnerHtml;
        }

        protected string GetHTMLNoAttr(string url, HtmlNode node, string selector, string[] settings)
        {
            if (node == null)
            {
                return "";
            }

            string[] keepAttributes = ["href", "src"];

            HtmlNodeCollection children = node.ChildNodes;
            foreach (var item in children)
            {
                //save the HTML and the values of specific attributes
                string saveHTML = GetHTMLNoAttr(url, item, selector, settings);//call the function recursevly to clear any children
                string[] saveAttributes = new string[keepAttributes.Length];

                for (int a = 0; a < keepAttributes.Length; a++)
                {
                    saveAttributes[a] = item.GetAttributeValue(keepAttributes[a], "");
                }

                item.RemoveAll();//this function clears the whole node, attributes AND children, while there is no function to clear only the attributes

                item.InnerHtml = saveHTML;
                for (int a = 0; a < keepAttributes.Length; a++)
                {
                    if (saveAttributes[a] == "")
                    {
                        continue;
                    }
                    
                    item.SetAttributeValue(keepAttributes[a], saveAttributes[a]);
                }
            }
            //here removal of custom attributes
            //will have to keep "src", "href"
            return node.InnerHtml;
        }
        protected string GetImage(string url, HtmlNode scanNode, string selector, string[] settings)
        {
            if (settings.Length < 3)
            {
                Console.WriteLine("Data attribute is not set!");
                return "";
            }
            string imageURL = scanNode.GetAttributeValue(settings[2], "");
            if (imageURL == "")
            {
                Console.WriteLine("No data for this attribute is found!");
                return "";
            }

            string[] splitURL = url.Split("/");
            return MainFunctions.LoadImage(imageURL, _settings["title"].ToString(), splitURL[splitURL.Length - 1].Trim());
        }
        protected string GetImages(string url, HtmlNode scanNode, string selector, string[] settings)
        {
            if (settings.Length < 4)
            {
                Console.WriteLine("Child selector and/or data attribute are not set!");
                return "";
            }

            StringBuilder foundImages = new StringBuilder("");
            HtmlNodeCollection imageNodes = scanNode.SelectNodes(selector + settings[2]);//this function selects nodes from the whole HTML, instead of only the children
            //I think there is an option to parse the content of the node and then select stuff from there
            string[] splitURL = url.Split("/");
            string first = "";
            foreach (HtmlNode imageNode in imageNodes)
            {
                string imageURL = imageNode.GetAttributeValue(settings[3], "");
                if (imageURL == "")
                {
                    continue;
                }
                string imageFile = MainFunctions.LoadImage(imageURL, _settings["title"].ToString(), splitURL[splitURL.Length - 1].Trim());
                foundImages.Append(first + imageFile);
                first = ", ";
            }
            return foundImages.ToString();
        }
    }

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
    public static class MainFunctions
    {
        private static string _baseDir = "htmls";
        private static HttpClient _client = new HttpClient();
        private static int _fetchCount = 0;

        private static string _foundImagesFolder = "";
        private static string _foundImagesFile = "";
        private static Dictionary<string, string>? _foundImages = null;

        private static StreamWriter? _outputFile = null;
        public static string GetPageSource(string url)
        {
            //HTMLs are saved on the system, so they don't get re-downloaded again
            //this helps with development, as it allows for a page's HTML to be readily available for processing, without having to make a new request
            Console.WriteLine("Loading URL: " + url + " :");
            url = CleanURL(url);

            string processURL = URLToFileDirectory(url);
            string[] dirSubs = processURL.Split("/");

            StringBuilder newFileDirSB = new StringBuilder(_baseDir);

            for (int i = 0; i < dirSubs.Length - 1; i++)
            {
                newFileDirSB.Append("/" + dirSubs[i]);
            }

            string newFileDir = newFileDirSB.ToString();

            //the following characters are not allowed for file names, so they are replaced with a short string
            //I only use the names to identify if a page's HTML has been saved or not

            string newFileName = StringToFileName(dirSubs[dirSubs.Length - 1]) + ".html";

            DirectoryInfo fullDir;
            fullDir = Directory.CreateDirectory(newFileDir);

            string newFullFile = newFileDir + "/" + newFileName;
            string result = "";
            bool fileFound = File.Exists(newFullFile);
            if (!fileFound)
            {
                HttpResponseMessage response = GetResponse(url);
                if (response == null)
                {
                    return "";
                }

                string _html = response.Content.ReadAsStringAsync().Result;
                using (StreamWriter outputFile = new StreamWriter(newFullFile))
                {
                    //save the newly dowloaded HTML
                    outputFile.WriteLine(_html);
                }
                result = _html;
                Console.WriteLine("New file created!");
            }
            else
            {
                string readContents;
                using (StreamReader streamReader = new StreamReader(newFullFile, Encoding.UTF8))
                {
                    //load already saved HTML
                    readContents = streamReader.ReadToEnd();
                }
                result = readContents;
                Console.WriteLine("URL has already been loaded!");
            }

            return result;
        }

        public static string GetPageSource(string url, string domain)
        {
            //in case the given URL is missing the domain
            if (url.Contains(domain))
            {
                return GetPageSource(url);
            }
            return GetPageSource(domain + url);
        }

        public static HttpResponseMessage GetResponse(string url, int sleepTime = 0, int retrySleepTime = 60000)
        {
            _fetchCount++;
            //in case the target website blocks requests, that are sent in short amounts of time
            Console.WriteLine("Fetching (in " + sleepTime + " ms)... ");
            Thread.Sleep(sleepTime);
            _client.DefaultRequestHeaders.UserAgent.ParseAdd("Mozilla/5.0 (Windows NT 10.0; Win64; x64) AppleWebKit/537.36 (KHTML, like Gecko) Chrome/58.0.3029.110 Safari/537");
            HttpResponseMessage response = null;
            try
            {
                response = _client.GetAsync(url).Result;
            }
            catch (Exception e)
            {
                //there may be different reasons for a malformed URL
                Console.WriteLine(e.ToString());
                return null;
            }
            int attempts = 0;
            while (response.StatusCode != HttpStatusCode.OK && attempts < 5)//for now I am only looking for status 200
            {
                _client = new HttpClient();//the status code does not tell any information about why it was returned
                //a new client is created, in case the previous one was blocked, and that block is disguised as some error code
                _client.DefaultRequestHeaders.UserAgent.ParseAdd("Mozilla/5.0 (Windows NT 10.0; Win64; x64) AppleWebKit/537.36 (KHTML, like Gecko) Chrome/58.0.3029.110 Safari/537");
                attempts++;
                Console.WriteLine("URL returned status " + response.StatusCode + ". Attempting to load again (in " + retrySleepTime + " ms)...");
                Thread.Sleep(retrySleepTime);

                try
                {
                    response = _client.GetAsync(url).Result;
                }
                catch (Exception e)
                {
                    //there may be different reasons for a malformed URL
                    Console.WriteLine(e.ToString());
                    return null;
                }
            }

            if (attempts >= 5)
            {
                return null;
            }

            return response;
        }

        public static HtmlDocument GetHTMLDocument(string url)
        {
            //parse the HTML
            string pageHTML = GetPageSource(url);

            if (pageHTML == "")
            {
                Console.WriteLine("Could not load URL " + url);
                return null;
            }

            Console.Write("Processing HTML...");
            HtmlDocument htmlDoc = new HtmlDocument();
            htmlDoc.LoadHtml(pageHTML);
            Console.WriteLine("Done!");
            return htmlDoc;
        }
        public static HtmlDocument GetHTMLDocument(string url, string domain)
        {
            //in case the given URL is missing the domain
            if (url.Contains(domain))
            {
                return GetHTMLDocument(url);
            }
            return GetHTMLDocument(domain + url);
        }

        public static string LoadImage(string url, string domain, string newName = "")
        {
            Console.WriteLine("Loading image: " + url + " :");
            string URLKey = NoDomainURL(url, domain);//making the key shorter; there may be a limit to how big the .txt file can be
            //Uri uri = new Uri(url);
            //string baseURL = uri.GetLeftPart(UriPartial.Path);
            //string cleanURL = CleanURL(url);
            
            if (newName == "")
            {
                newName = Path.GetFileNameWithoutExtension(url);
            }
            newName = StringToFileName(newName);

            //an image's link may have one extention, but that same link may be redirecting to a file with a different format
            //need to keep track of which link returns which file
            //using the link, I can determine if the file has been downloaded
            //downloaded files can potentially have identical names, but are loaded from different URLs

            if (_foundImages == null)
            {
                _foundImages = new Dictionary<string, string>();

                //create images folder for selected domain
                Console.WriteLine("Looking up and setting up found images folder...");
                _foundImagesFolder = "images/" + domain;

                DirectoryInfo domainDir;
                domainDir = Directory.CreateDirectory(_foundImagesFolder);
                //create found images file, or load file if one is already created:
                //  each row has the found link and the file that was created
                if (_foundImagesFile == "")
                {
                    _foundImagesFile = _foundImagesFolder + "/foundImages.txt";
                }

                Console.WriteLine("Looking up found images file...");
                bool imagesFilefileFound = File.Exists(_foundImagesFile);
                if (imagesFilefileFound)
                {
                    Console.WriteLine("   File found! Loading...");
                    string readContents;
                    using (StreamReader streamReader = new StreamReader(_foundImagesFile, Encoding.UTF8))
                    {
                        readContents = streamReader.ReadToEnd();
                    }
                    string fileContents = readContents;
                    string[] rows = fileContents.Split('\n');
                    foreach (string row in rows)
                    {
                        string[] URLImage = row.Split(" ");
                        if (URLImage.Length >= 2)
                        {
                            _foundImages[URLImage[0].Trim()] = URLImage[1].Trim();
                        }
                    }
                }
                else
                {
                    Console.WriteLine("   File not found - it will be created.");
                }

                _outputFile = new StreamWriter(_foundImagesFile, true);

            }
            //save images into that folder
            //URL has been found
            Console.WriteLine("   Looking up...");
            if (_foundImages.ContainsKey(URLKey))
            {
                string imageFile = _foundImages[URLKey].Trim();
                //but check if the file is still downloaded
                if (File.Exists(imageFile))
                {
                    Console.WriteLine("   Found already downloaded image: " + imageFile);
                    return imageFile;
                }
            }

            HttpResponseMessage response = GetResponse(url);
            if (response == null)
            {
                return "";
            }

            string[] mediaType = response.Content.Headers.ContentType.MediaType.Split("/");//I am not expecting to have less than two substrings; I could be wrong
            string fullFileName = _foundImagesFolder + "/" + newName + "." + mediaType[1];
            //TO DO:
            //check for image files with identical names, but different download links
            int count = 2;
            while (File.Exists(fullFileName))//there is a file with the same name, but comes from a different link
            {
                fullFileName = _foundImagesFolder + "/" + newName + "-" + count + "." + mediaType[1];
                count++;
            }
            using (var fs = new FileStream(fullFileName, FileMode.OpenOrCreate))
            {
                response.Content.ReadAsStream().CopyTo(fs);
            }

            //if (URLKey == "cdn/img/products/1280/shelly-flood-datcik-za-navodnenie-copy-6a2bf57502fdf.jpeg?width=1920&amp;height=1920&amp;v=1781265781")
            //{
            //    Console.WriteLine("HEY");
            //}
            _foundImages[URLKey] = fullFileName;
            _outputFile.WriteLine(URLKey + " " + fullFileName);

            return fullFileName;
        }

        public static void SaveFoundImagesFile()
        {
            _outputFile.Dispose();
            //free the file, so it can be re-generated
            using (_outputFile = new StreamWriter(_foundImagesFile, append: false, Encoding.UTF8))
            {
                foreach (var foundImage in _foundImages)
                {
                    _outputFile.WriteLine(foundImage.Key + " " + foundImage.Value);
                }
            } // Dispose() flushes and closes
            //_outputFile = new StreamWriter(_foundImagesFile, false);
            //foreach (var foundImage in _foundImages)
            //{
            //    _outputFile.WriteLine(foundImage.Key + " " + foundImage.Value);
            //}
            //_outputFile.Dispose();
        }

        public static string CleanURL(string url)
        {
            url = url.Replace("&amp;", "&");
            return url;
        }

        public static string NoDomainURL(string url, string domain)
        {
            string URLKey = url.Replace("http://", "");
            URLKey = URLKey.Replace("https://", "");
            URLKey = URLKey.Replace(domain + "/", "");
            return URLKey;
        }

        public static string URLToFileDirectory(string url, bool cleanURL = false)
        {
            if (cleanURL)
            {
                url = CleanURL(url);
            }
            string processURL = url.Replace("https://", "");
            processURL = processURL.Replace("http://", "");
            return processURL;
        }

        public static string StringToFileName(string str)
        {
            StringBuilder newFileNameSB = new StringBuilder(str);
            newFileNameSB.Replace("\\", "[bs]");
            newFileNameSB.Replace("/", "[fs]");
            newFileNameSB.Replace(":", "[sc]");
            newFileNameSB.Replace("*", "[as]");
            newFileNameSB.Replace("?", "[qm]");
            newFileNameSB.Replace("\"", "[dq]");
            newFileNameSB.Replace("<", "[al]");
            newFileNameSB.Replace(">", "[ar]");
            newFileNameSB.Replace("|", "[vl]");
            return newFileNameSB.ToString();
        }

        public static int fetchCount {
            get { return _fetchCount; }
        }
    }
    */
}

/*
TO DO:
Divide program into .DLL files
    Each .DLL file will contain the cutom logic for each crawler
    .DLL files will be loaded on runtime, after the user selects which crawler they need to run
Add at least one more crawler

DONE:
Load HTML function:
    load and return HTML from a URL
    save loaded HTML in a file
    check if a URL's HTML has already been saved in a file before making a request

Interface for settings:
    single page test links
    base listing links
    before full crawl functions
    after full crawl functions
    before single page crawl functions
    after single page crawl functions
    listing item seelctor
    data selectors and functions to read data:
        read as plain text
        read as plain HTML
        read list of single values
        read list of groups of values
        custom data reading functions
*/