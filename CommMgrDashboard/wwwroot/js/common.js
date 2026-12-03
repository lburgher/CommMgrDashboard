'use strict';

// The parts of ADS's Scripts/app/common.js that dashboard.js uses.

/**
 * Make AJAX request.
 *
 * @param {string} requestType - The HTTP method to use for the request (e.g., 'GET', 'POST').
 * @param {string} url - The URL endpoint for the AJAX request.
 * @param {function} successCallback - Called if the request succeeds.
 * @param {function} errorCallback - Called if the request fails.
 * @param {any} [data=null] - Data to send. For 'POST' or 'PUT' it is sent as JSON.
 * @param {string} [contentType='application/json'] - The content type of the request.
 * @param {boolean} [isAsync=true] - Whether the request is asynchronous.
 * @param {string} [dataType='json'] - The type of data expected back.
 */
const ajaxCall = (requestType, url, successCallback, errorCallback, data = null, contentType = 'application/json', isAsync = true, dataType = 'json') => {
    try {
        $.ajax({
            url: url,
            type: requestType,
            data: (requestType === 'POST' || requestType === 'PUT') ? JSON.stringify(data) : data,
            dataType: dataType,
            contentType: contentType,
            success: successCallback,
            error: errorCallback,
            async: isAsync
        });
    } catch (err) {
        showMessage(`Error while making AJAX request to ${url}. ${err.name} : ${err.message}`, 'error');
    }
};

/**
 * Format error message based on XmlHttpRequest status code and error.
 * @param {Object} jqXhr - The jQuery XMLHttpRequest object.
 * @param {string} error - The error string.
 * @returns {string} Formatted error message.
 */
var formatErrorMessage = function (jqXhr, error) {
    if (!jqXhr) {
        return error ? `${error}` : 'An unexpected error occurred.';
    }

    switch (jqXhr.status) {
        case 0:
            return "You're offline, or the app has stopped. Check that it is still running.";
        case 404:
            return 'The requested resource was not found.';
        case 401:
            return 'Your session has expired. Please log in again to continue.';
        case 403:
            return 'Access denied. You do not have permission to access this resource.';
        case 500:
            return 'A server error occurred. Please try again later.';
        default:
            if (!error) {
                return 'An unexpected error occurred.';
            }

            switch (error) {
                case 'parsererror':
                    return 'Failed to parse the server response.';
                case 'timeout':
                    return 'The request timed out. Please try again.';
                case 'abort':
                    return 'The request was aborted.';
                default:
                    return error;
            }
    }
};

/**
 * Checks if the provided toaster type is valid.
 * @param {string} type - The toaster type to check.
 * @returns {boolean} True if the type is 'success', 'error', 'warning' or 'info'.
 */
const validToasterType = (type) => {
    const allowedTypes = new Set(['success', 'error', 'warning', 'info']);
    return allowedTypes.has(type);
};

/**
 * Show a toaster message in the middle of the page.
 * @param {string} message - The message to display.
 * @param {'success' | 'error' | 'warning' | 'info'} type - The type of message.
 * @param {string} [headline=null] - The headline of the message.
 */
const showMessage = (message, type, headline = null) => {

    if (!validToasterType(type)) {
        console.error(`Invalid message type: ${type}. Allowed types are: success, error, warning, info`);
        return;
    }

    toastr[type](message, headline, getToasterOptions());
};

/**
 * Get default toaster options.
 * @returns {Object} Toaster options object.
 */
function getToasterOptions() {
    return {
        closeButton: false,
        debug: false,
        newestOnTop: true,
        progressBar: true,
        preventDuplicates: true,
        positionClass: 'toast-middle-center',
        onClick: null,

        showDuration: 300,
        hideDuration: 1000,
        timeOut: 5000,
        extendedTimeOut: 1000,

        showEasing: 'swing',
        hideEasing: 'linear',
        showMethod: 'fadeIn',
        hideMethod: 'fadeOut',
        bodyOutputType: 'trustedHtml'
    };
}
