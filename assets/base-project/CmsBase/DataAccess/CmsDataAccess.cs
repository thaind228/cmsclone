using CMS.Utility;

namespace CmsBase.DataAccess;

public partial class CmsDataAccess
{
    private readonly DBHelper _db;

    public CmsDataAccess(DBHelper db)
    {
        _db = db;
    }
}
