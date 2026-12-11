import axios from 'axios';
import Cookies from 'js-cookie';
import i18n from "../i18n";

axios.interceptors.response.use(
  (response) => response,
  async (error) => {
    const originalRequest = error.config;

    if (error.response && error.response.status === 401 && !originalRequest._retry) {
      originalRequest._retry = true;
      try {
        const refreshedData = await refreshToken();
        const newAccessToken = refreshedData.token;

        Cookies.set('accessToken', newAccessToken, {
          expires: 7,
          secure: true,
          sameSite: 'Strict',
        });

        axios.defaults.headers.common['Authorization'] = `Bearer ${newAccessToken}`;
        originalRequest.headers['Authorization'] = `Bearer ${newAccessToken}`;

        return axios(originalRequest);
      } catch (refreshError) {
        console.error('Refresh token failed:', refreshError.response ? refreshError.response.data : refreshError.message);
        Cookies.remove('accessToken');
        Cookies.remove('refreshToken');
        Cookies.remove('user');
        rememberTabAccount();

        startAuthSession();
        window.location.href = '/login';
        return Promise.reject(refreshError);
      }
    }

    return Promise.reject(error);
  }
);

const API_URL = "https://localhost:6061/api/account";

const cookieOptions = {
  expires: 7,
  secure: true,
  sameSite: 'Strict',
};

// Password reset with a one-time code. Each call returns { ok, data } instead of throwing,
// so the page can show the server's message, retryAfterSeconds and attemptsLeft.
const postResetStep = async (path, body) => {
  try {
    const response = await axios.post(`${API_URL}/password/${path}`, body);
    return { ok: true, data: response.data };
  } catch (error) {
    return {
      ok: false,
      status: error.response?.status,
      data: error.response?.data ?? { message: i18n.t("errors.noServer") },
    };
  }
};

export const requestPasswordReset = (email) => postResetStep('forgot', { email });
export const verifyPasswordResetCode = (email, code) => postResetStep('verify-code', { email, code });
export const resetPassword = (email, resetToken, newPassword) =>
  postResetStep('reset', { email, resetToken, newPassword });

export const isAuthorized = () => {
  const user = Cookies.get('user');
  return Boolean(user);
};

export const getUserById = async (userId) => {
  try{
    const token = getCurrentToken();
    const response = await axios.get(`${API_URL}/${userId}`,
      {
        headers: {
        Authorization: `Bearer ${token}`,
      },
    });

    return response.data;
  } catch (error) {
    console.error(error);
  }
}

export const login = async (emailOrUsername, password) => {
  try {
    const response = await axios.post(`${API_URL}/Login`, { emailOrUsername, password });

    if (response.data.token && response.data.refreshToken && response.data.user) {
      Cookies.set('accessToken', response.data.token, cookieOptions);
      Cookies.set('refreshToken', response.data.refreshToken, cookieOptions);
      Cookies.set('user', JSON.stringify(response.data.user), cookieOptions);
      rememberTabAccount();

      startAuthSession();
    }

    return response.data;
  } catch (error) {
    console.error('Login failed:', error.response?.data || error.message);
    throw new Error(error.response?.data?.message || i18n.t("errors.loginFailed"));
  }
};

export const register = async (userData) => {
  try {
    const response = await axios.post(`${API_URL}/Register`, userData);
 
    if (response.data.token && response.data.refreshToken && response.data.newUser) {
      Cookies.set('accessToken', response.data.token, cookieOptions);
      Cookies.set('refreshToken', response.data.refreshToken, cookieOptions);
      Cookies.set('user', JSON.stringify(response.data.newUser), cookieOptions);
      rememberTabAccount();

      startAuthSession();
    }

    return response.data;
  } catch (error) {
    console.error('Registration failed:', error.response?.data || error.message);
    throw new Error(error.response?.data?.message || i18n.t("errors.registerFailed"));
  }
};

export const logout = async () => {
  try {
    const token = getCurrentToken();

    await axios.post(
      `${API_URL}/Logout`, {},
      {
        headers: {
          'Authorization': `Bearer ${token}`,
        },
      }
    );

    Cookies.remove('accessToken');
    Cookies.remove('refreshToken');
    Cookies.remove('user');
    rememberTabAccount();

    startAuthSession();
  } catch (error) {
    console.error('Logout failed:', error.response?.data || error.message);
    throw new Error(error.response?.data?.message || i18n.t("errors.logoutFailed"));
  }
};

// Fired after the stored user changes, so already rendered components (e.g. the navbar
// avatar) can refresh without reloading the page.
export const USER_UPDATED_EVENT = 'auth:user-updated';

export const updateUser = async (formData) => {
  try {
    const token = getCurrentToken();
    const response = await axios.put(`${API_URL}/Edit`, formData, {
      headers: {
        'Authorization': `Bearer ${token}`,
        "Content-Type": "multipart/form-data",
      },
    });
    Cookies.set('user', JSON.stringify(response.data), cookieOptions);
    window.dispatchEvent(new Event(USER_UPDATED_EVENT));
    return response.data;
  } catch (error) {
    console.error(error);
    // Surface the server's reason (e.g. "Email is already registered.") to the form.
    throw new Error(error.response?.data?.message || i18n.t("errors.profileFailed"));
  }
}

export const getCurrentToken = () => {
  const token = Cookies.get('accessToken');
  if (!token) {
    console.warn('Access token is not available.');
  }
  return token;
};

export const getCurrentUser = () => {
  const user = Cookies.get('user');
  return user ? JSON.parse(user) : null;
};

export const isAdmin = () => {
  const userCookie = Cookies.get('user');
  if (!userCookie) return false;

  try {
    const user = JSON.parse(userCookie);
    return user.role === 'admin';
  } catch (error) {
    console.error("Error:", error);
    return false;
  }
};

export const getCurrentUsername = () => {
  const userCookie = Cookies.get('user');

    if (!userCookie) {
        console.error("Cookie was not found.");
        return null;
    }

    try {
        const userData = JSON.parse(decodeURIComponent(userCookie));
        return userData.username;
    } catch (error) {
        console.error("Error:", error);
        return null;
    }
};

export const getCurrentUserId = () => {
  const userCookie = Cookies.get('user');

    if (!userCookie) {
        return null;
    }

    try {
        const userData = JSON.parse(decodeURIComponent(userCookie));
        return userData.id;
    } catch (error) {
        console.error("Error:", error);
        return null;
    }
};

// The account this tab shows. Cookies are shared by all tabs, so another tab can sign in
// as someone else; useAccountSwitchReload compares the two and reloads the tab.
// Every sign-in and sign-out made in this tab updates it, so this tab is not reloaded by its own change.
let tabAccountId = null;

// Every login, registration and logout starts a new session, even for the same account: the assistant's
// conversation belongs to one session only. Kept in localStorage, so that the other tabs notice it too.
const AUTH_SESSION_KEY = "auth-session";
export const AUTH_SESSION_EVENT = "auth:session-changed";

export const getAuthSession = () => {
  try {
    return localStorage.getItem(AUTH_SESSION_KEY) || "";
  } catch {
    return "";
  }
};

const startAuthSession = () => {
  try {
    localStorage.setItem(AUTH_SESSION_KEY, `${Date.now()}-${Math.random().toString(36).slice(2)}`);
  } catch {
    // Private mode: this tab is still told below.
  }
  window.dispatchEvent(new Event(AUTH_SESSION_EVENT));
};

export const rememberTabAccount = () => {
  tabAccountId = getCurrentUserId();
};

export const accountChangedElsewhere = () => getCurrentUserId() !== tabAccountId;

export const refreshToken = async () => {
  try {
    const refreshToken = Cookies.get('refreshToken');
    const token = Cookies.get('accessToken');

    if (!refreshToken || !token) {
      throw new Error('No tokens available for refreshing.');
    }

    const response = await axios.post(`${API_URL}/refresh-token`, {
      token: token,
      refreshToken: refreshToken,
    });

    if (response.data.token && response.data.refreshToken) {
      Cookies.set('accessToken', response.data.token, cookieOptions);
      Cookies.set('refreshToken', response.data.refreshToken, cookieOptions);
    }

    return response.data;
  } catch (error) {
    console.error('Token refresh failed:', error.response?.data || error.message);
    throw new Error(error.response?.data?.message || i18n.t("errors.sessionExpired"));
  }
};
