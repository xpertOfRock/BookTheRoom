import axios from "axios";
import { getCurrentToken } from "./auth";

const API_URL = "https://localhost:6061/api/comment";

export const postComment = async ({description, propertyId, propertyType, userScore }) => {
  try {
    const token = getCurrentToken();

    const response = await axios.post(
      `${API_URL}`,
      { description, propertyId, propertyType, userScore },
      {
        headers: {
          Authorization: `Bearer ${token}`,
          'Content-Type': 'application/json',
        },
      }
    );
    return response.data;
  } catch (error) {
    console.error(
      "Error adding a new comment:",
      error.response ? error.response.data : error.message
    );
    // Rethrow with a readable reason: swallowing the error made a failed review disappear silently.
    const data = error.response?.data;
    throw new Error(
      (typeof data === "string" && data) ||
        data?.message ||
        data?.ValidationErrors ||
        (error.response?.status === 401 ? "Your session has expired. Please log in again." : "") ||
        "Couldn't post your review. Please try again."
    );
  }
};

export const getUserComments = async ( filter ) => {
  const token = getCurrentToken();

  try {
    const params = {
      search: filter?.search,
      sortItem: filter?.sortItem,
      sortOrder: filter?.sortOrder,
      itemsCount: filter?.itemsCount,
      page: filter?.page
    };

    const result = await axios.get(`${API_URL}/user-comments`, { params,
        headers: {
            'Authorization': `Bearer ${token}`,
          },
       },
    );
    return result.data.comments;
  } catch (e) {
    console.error(e);
  }
}