using System.Collections.Generic;
using System.Linq;

namespace ERP.Common.Models
{
    public class CustomIdentityResult
    {
        public bool Succeeded { get; set; }
        public IEnumerable<CustomIdentityError> Errors { get; set; }

        public static CustomIdentityResult Success => new CustomIdentityResult { Succeeded = true, Errors = new List<CustomIdentityError>() };

        public static CustomIdentityResult Failed(params CustomIdentityError[] errors)
        {
            return new CustomIdentityResult
            {
                Succeeded = false,
                Errors = errors
            };
        }
    }

    public class CustomIdentityError
    {
        public string Code { get; set; }
        public string Description { get; set; }
    }
}