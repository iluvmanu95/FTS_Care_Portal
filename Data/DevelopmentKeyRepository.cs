using System.Collections.Concurrent;
using System.Xml.Linq;
using Microsoft.AspNetCore.DataProtection.Repositories;

namespace FTS_Care_Portal.Data;

internal sealed class DevelopmentKeyRepository : IXmlRepository
{
    private readonly ConcurrentQueue<XElement> elements = new();

    public IReadOnlyCollection<XElement> GetAllElements() => elements.Select(element => new XElement(element)).ToArray();
    public void StoreElement(XElement element, string friendlyName) => elements.Enqueue(new XElement(element));
}
